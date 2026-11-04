using L20.Messaging.Carts;
using L20.Messaging.Inventory;
using L20.Messaging.Messaging;
using L20.Messaging.Ordering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace L20.Messaging.Tests;

public class ExpiredCartCleanerTests
{
    // Exercise 1: FakeTimeProvider drives the PeriodicTimer, so no real waiting is needed.
    [Fact]
    public async Task RemovesOnlyExpiredCarts_OnEachTick()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var carts = new InMemoryCartStore();
        carts.Save(new Cart(Guid.NewGuid(), time.GetUtcNow().AddHours(-30)));   // expired
        carts.Save(new Cart(Guid.NewGuid(), time.GetUtcNow().AddHours(-1)));    // fresh
        var cleaner = new ExpiredCartCleaner(carts, time, NullLogger<ExpiredCartCleaner>.Instance);

        await cleaner.StartAsync(TestContext.Current.CancellationToken);

        // Since .NET 10, ExecuteAsync runs on a background thread, so the timer may not exist yet
        // when StartAsync returns. Keep advancing time (one interval at a time) until the tick happens.
        for (int i = 0; i < 100 && carts.Count != 1; i++)
        {
            time.Advance(ExpiredCartCleaner.Interval);
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        await cleaner.StopAsync(TestContext.Current.CancellationToken);
        carts.Count.ShouldBe(1);   // the 30-hour-old cart is gone; the 1-hour-old one stays
    }
}

public sealed class MessagingFixture : IAsyncDisposable
{
    public ServiceProvider Services { get; }
    public InMemoryMessageBus Bus => Services.GetRequiredService<InMemoryMessageBus>();

    private MessagingFixture(ServiceProvider services) => Services = services;

    public static async Task<MessagingFixture> CreateAsync()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMessagingDemo();
        var sp = services.BuildServiceProvider();
        await MessagingSetup.InitializeAsync(sp);
        return new MessagingFixture(sp);
    }

    public async Task<Guid> PlaceOrderAsync(string sku, int qty, decimal total)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PlaceOrderHandler>().HandleAsync(sku, qty, total, TestContext.Current.CancellationToken);
    }

    public Task<int> RelayAsync() => Services.GetRequiredService<OutboxRelay>().PublishPendingAsync(TestContext.Current.CancellationToken);

    public async Task<T> QueryAsync<TContext, T>(Func<TContext, Task<T>> query) where TContext : DbContext
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<TContext>());
    }

    public async ValueTask DisposeAsync()
    {
        Services.GetRequiredService<L20.Messaging.DemoConnections>().Dispose();
        await Services.DisposeAsync();
    }
}

public class OutboxTests
{
    [Fact]
    public async Task PlacingAnOrder_WritesOrderAndMessage_ButPublishesNothing()
    {
        await using var f = await MessagingFixture.CreateAsync();

        await f.PlaceOrderAsync("TENT", 1, 100m);

        (await f.QueryAsync<OrdersDbContext, int>(db => db.Outbox.CountAsync())).ShouldBe(1);
        f.Bus.Published.ShouldBeEmpty();   // the relay publishes, not the request
    }

    [Fact]
    public async Task BrokerOutage_MessageStaysInOutbox_AndIsDeliveredLater()
    {
        await using var f = await MessagingFixture.CreateAsync();
        await f.PlaceOrderAsync("TENT", 1, 100m);

        f.Bus.FailWhen = _ => true;                      // "crash" between commit and publish
        (await f.RelayAsync()).ShouldBe(0);
        var stored = await f.QueryAsync<OrdersDbContext, OutboxMessage>(db => db.Outbox.SingleAsync());
        stored.ProcessedAt.ShouldBeNull();
        stored.Attempts.ShouldBe(1);

        f.Bus.FailWhen = null;                           // broker recovers
        (await f.RelayAsync()).ShouldBe(1);
        f.Bus.Published.ShouldContain(e => e.Type == nameof(OrderPlaced));
        (await f.RelayAsync()).ShouldBe(0);              // nothing left to send
    }
}

public class IdempotentConsumerTests
{
    // Exercise 4: the same message delivered twice reserves stock once.
    [Fact]
    public async Task DuplicateDelivery_ReservesOnce()
    {
        await using var f = await MessagingFixture.CreateAsync();
        var envelope = Envelope.For(new OrderPlaced(Guid.NewGuid(), "TENT", 3, 300m));
        var consumer = f.Services.GetRequiredService<ReserveStockOnOrderPlaced>();

        await consumer.HandleAsync(envelope, TestContext.Current.CancellationToken);
        await consumer.HandleAsync(envelope, TestContext.Current.CancellationToken);

        var tent = await f.QueryAsync<InventoryDbContext, StockItem>(db => db.Stock.SingleAsync(s => s.Sku == "TENT"));
        tent.Reserved.ShouldBe(3);
        tent.Available.ShouldBe(7);
    }
}

public class SagaTests
{
    private static async Task<Order> RunAsync(MessagingFixture f, string sku, int qty, decimal total)
    {
        var id = await f.PlaceOrderAsync(sku, qty, total);
        await f.RelayAsync();   // publishes OrderPlaced; the in-memory bus runs the rest of the chain
        return await f.QueryAsync<OrdersDbContext, Order>(db => db.Orders.SingleAsync(o => o.Id == id));
    }

    [Fact]
    public async Task HappyPath_ConfirmsOrder()
    {
        await using var f = await MessagingFixture.CreateAsync();

        (await RunAsync(f, "TENT", 2, 398m)).Status.ShouldBe(OrderStatus.Confirmed);
        f.Bus.Published.ShouldContain(e => e.Type == nameof(OrderConfirmed));
    }

    [Fact]
    public async Task NotEnoughStock_RejectsOrder()
    {
        await using var f = await MessagingFixture.CreateAsync();

        var order = await RunAsync(f, "STOVE", 5, 250m);

        order.Status.ShouldBe(OrderStatus.Rejected);
        order.RejectionReason!.ShouldContain("stock");
    }

    [Fact]
    public async Task PaymentDeclined_RejectsOrder_AndReleasesStock()
    {
        await using var f = await MessagingFixture.CreateAsync();

        var order = await RunAsync(f, "TENT", 1, 5_000m);

        order.Status.ShouldBe(OrderStatus.Rejected);
        var tent = await f.QueryAsync<InventoryDbContext, StockItem>(db => db.Stock.SingleAsync(s => s.Sku == "TENT"));
        tent.Available.ShouldBe(10);   // compensation put it back
        tent.Reserved.ShouldBe(0);
    }
}
