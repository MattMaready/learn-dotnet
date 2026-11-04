using L20.Messaging.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace L20.Messaging.Ordering;

public enum OrderStatus { Placed, Confirmed, Rejected }

public sealed class Order
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Sku { get; init; }
    public int Quantity { get; init; }
    public decimal Total { get; init; }
    public OrderStatus Status { get; set; } = OrderStatus.Placed;
    public string? RejectionReason { get; set; }
}

// Exercise 3: the outbox table. Rows are written in the SAME transaction as the business change.
public sealed class OutboxMessage
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Type { get; init; }
    public required string Payload { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
}

public sealed class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        b.Properties<decimal>().HaveConversion<double>();
        b.Properties<DateTimeOffset>().HaveConversion<long>();   // EF's built-in DateTimeOffset -> long (sortable on SQLite)
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Order>().Property(o => o.Status).HasConversion<string>();
        b.Entity<OutboxMessage>().HasIndex(m => new { m.ProcessedAt, m.OccurredAt });
    }
}

public sealed class PlaceOrderHandler(OrdersDbContext db, TimeProvider time)
{
    public async Task<Guid> HandleAsync(string sku, int quantity, decimal total, CancellationToken ct)
    {
        var order = new Order { Sku = sku, Quantity = quantity, Total = total };
        db.Orders.Add(order);

        var envelope = Envelope.For(new OrderPlaced(order.Id, sku, quantity, total));
        db.Outbox.Add(new OutboxMessage { Id = envelope.MessageId, Type = envelope.Type, Payload = envelope.Payload, OccurredAt = time.GetUtcNow() });

        // ONE SaveChanges = one transaction: the order and its "OrderPlaced" message are
        // committed together, or not at all. Nothing is published here; that's the relay's job.
        await db.SaveChangesAsync(ct);
        return order.Id;
    }
}

// The relay: reads unsent outbox rows and publishes them. If publishing fails, the row stays
// unsent and is retried next time, so a crash between "commit" and "publish" loses nothing.
public sealed class OutboxRelay(IServiceScopeFactory scopes, IMessageBus bus, TimeProvider time, ILogger<OutboxRelay> logger)
{
    public async Task<int> PublishPendingAsync(CancellationToken ct, int batchSize = 50)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();

        var pending = await db.Outbox
            .Where(m => m.ProcessedAt == null)
            .OrderBy(m => m.OccurredAt)
            .Take(batchSize)
            .ToListAsync(ct);

        int published = 0;
        foreach (var message in pending)
        {
            try
            {
                await bus.PublishAsync(new Envelope(message.Id, message.Type, message.Payload), ct);
                message.ProcessedAt = time.GetUtcNow();
                published++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                message.Attempts++;
                message.LastError = ex.Message;
                logger.LogWarning(ex, "Publishing outbox message {MessageId} failed (attempt {Attempts})", message.Id, message.Attempts);
                break;   // keep order: don't publish later messages before this one
            }
        }

        await db.SaveChangesAsync(ct);
        return published;
    }
}

public sealed class OutboxRelayService(OutboxRelay relay, TimeProvider time, ILogger<OutboxRelayService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try { await relay.PublishPendingAsync(stoppingToken); }
            catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogError(ex, "Outbox relay failed"); }
        }
    }
}
