using L20.Messaging.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace L20.Messaging.Inventory;

public sealed class StockItem
{
    public required string Sku { get; init; }
    public int Available { get; set; }
    public int Reserved { get; set; }
}

public sealed class StockReservation
{
    public Guid OrderId { get; init; }   // primary key: at most one reservation per order
    public required string Sku { get; init; }
    public int Quantity { get; init; }
}

// Exercise 4: the INBOX. Recording the message ID in the same transaction as the work makes the
// consumer idempotent: a redelivered message finds its ID already there and is skipped.
public sealed class ProcessedMessage
{
    public Guid Id { get; init; }
}

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    public DbSet<StockItem> Stock => Set<StockItem>();
    public DbSet<StockReservation> Reservations => Set<StockReservation>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<StockItem>().HasKey(s => s.Sku);
        b.Entity<StockReservation>().HasKey(r => r.OrderId);
        b.Entity<ProcessedMessage>().HasKey(m => m.Id);
    }
}

public sealed class ReserveStockOnOrderPlaced(IServiceScopeFactory scopes, IMessageBus bus, ILogger<ReserveStockOnOrderPlaced> logger)
{
    public async Task HandleAsync(Envelope envelope, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();

        if (await db.ProcessedMessages.AnyAsync(m => m.Id == envelope.MessageId, ct))
        {
            logger.LogInformation("Skipping duplicate message {MessageId}", envelope.MessageId);
            return;
        }

        var order = envelope.Read<OrderPlaced>();
        var item = await db.Stock.FindAsync([order.Sku], ct);
        Envelope reply;

        if (item is null || item.Available < order.Quantity)
        {
            reply = Envelope.For(new StockReservationFailed(order.OrderId, $"Not enough {order.Sku} in stock"));
        }
        else
        {
            item.Available -= order.Quantity;
            item.Reserved += order.Quantity;
            db.Reservations.Add(new StockReservation { OrderId = order.OrderId, Sku = order.Sku, Quantity = order.Quantity });
            reply = Envelope.For(new StockReserved(order.OrderId));
        }

        db.ProcessedMessages.Add(new ProcessedMessage { Id = envelope.MessageId });
        await db.SaveChangesAsync(ct);   // stock change + inbox row: one transaction

        // (A production consumer would write this reply to ITS OWN outbox, not publish directly.)
        await bus.PublishAsync(reply, ct);
    }
}

// Exercise 5: compensation. Undo a reservation when the saga says payment failed.
public sealed class ReleaseStockHandler(IServiceScopeFactory scopes)
{
    public async Task HandleAsync(Envelope envelope, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        var orderId = envelope.Read<ReleaseStock>().OrderId;

        var reservation = await db.Reservations.FindAsync([orderId], ct);
        if (reservation is null) return;   // already released: releasing is idempotent too

        var item = await db.Stock.FindAsync([reservation.Sku], ct);
        item!.Available += reservation.Quantity;
        item.Reserved -= reservation.Quantity;
        db.Reservations.Remove(reservation);
        await db.SaveChangesAsync(ct);
    }
}
