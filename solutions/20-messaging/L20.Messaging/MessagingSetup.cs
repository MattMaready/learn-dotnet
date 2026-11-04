using L20.Messaging.Carts;
using L20.Messaging.Email;
using L20.Messaging.Inventory;
using L20.Messaging.Messaging;
using L20.Messaging.Ordering;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace L20.Messaging;

public static class MessagingSetup
{
    // Two separate databases, as two services would have. In-memory SQLite stays alive
    // as long as its connection is open, so the connections are singletons.
    public static IServiceCollection AddMessagingDemo(this IServiceCollection services)
    {
        var ordersConnection = new SqliteConnection("Data Source=:memory:");
        var inventoryConnection = new SqliteConnection("Data Source=:memory:");
        ordersConnection.Open();
        inventoryConnection.Open();
        services.AddSingleton(new DemoConnections(ordersConnection, inventoryConnection));

        services.AddDbContext<OrdersDbContext>(o => o.UseSqlite(ordersConnection));
        services.AddDbContext<InventoryDbContext>(o => o.UseSqlite(inventoryConnection));

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<InMemoryMessageBus>();
        services.AddSingleton<IMessageBus>(sp => sp.GetRequiredService<InMemoryMessageBus>());

        services.AddScoped<PlaceOrderHandler>();
        services.AddSingleton<OutboxRelay>();
        services.AddSingleton<ReserveStockOnOrderPlaced>();
        services.AddSingleton<ReleaseStockHandler>();
        services.AddSingleton<IPaymentGateway, FakePaymentGateway>();
        services.AddSingleton<OrderSaga>();

        services.AddSingleton<ICartStore, InMemoryCartStore>();
        services.AddSingleton<EmailQueue>();
        services.AddSingleton<IEmailSender, ConsoleEmailSender>();
        return services;
    }

    public static async Task InitializeAsync(IServiceProvider sp)
    {
        await using var scope = sp.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OrdersDbContext>().Database.EnsureCreatedAsync();
        var inventory = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        await inventory.Database.EnsureCreatedAsync();
        if (!await inventory.Stock.AnyAsync())
        {
            inventory.Stock.AddRange(new StockItem { Sku = "TENT", Available = 10 }, new StockItem { Sku = "STOVE", Available = 2 });
            await inventory.SaveChangesAsync();
        }

        // Wire the subscriptions, as a message library would from configuration.
        var bus = sp.GetRequiredService<InMemoryMessageBus>();
        var reserve = sp.GetRequiredService<ReserveStockOnOrderPlaced>();
        var release = sp.GetRequiredService<ReleaseStockHandler>();
        var saga = sp.GetRequiredService<OrderSaga>();
        bus.Subscribe(nameof(OrderPlaced), reserve.HandleAsync);
        bus.Subscribe(nameof(StockReserved), saga.OnStockReservedAsync);
        bus.Subscribe(nameof(StockReservationFailed), saga.OnStockReservationFailedAsync);
        bus.Subscribe(nameof(ReleaseStock), release.HandleAsync);
    }
}

public sealed record DemoConnections(SqliteConnection Orders, SqliteConnection Inventory) : IDisposable
{
    public void Dispose()
    {
        Orders.Dispose();
        Inventory.Dispose();
    }
}
