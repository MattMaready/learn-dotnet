using L20.Messaging.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace L20.Messaging.Ordering;

public interface IPaymentGateway
{
    Task<bool> ChargeAsync(Guid orderId, decimal amount, CancellationToken ct);
}

// Declines anything over $1,000, so the compensation path is easy to trigger.
public sealed class FakePaymentGateway : IPaymentGateway
{
    public Task<bool> ChargeAsync(Guid orderId, decimal amount, CancellationToken ct) => Task.FromResult(amount <= 1_000m);
}

// Exercise 5: an orchestrating saga.
//   OrderPlaced -> (inventory) StockReserved -> charge payment -> OrderConfirmed
//                                             \-> payment fails -> ReleaseStock (compensate) + order Rejected
//   OrderPlaced -> (inventory) StockReservationFailed -> order Rejected
// MassTransit state machines and NServiceBus sagas do this with persisted saga state,
// timeouts and retries. This hand-written version shows the shape of it.
public sealed class OrderSaga(IServiceScopeFactory scopes, IMessageBus bus, IPaymentGateway payments)
{
    public async Task OnStockReservedAsync(Envelope envelope, CancellationToken ct)
    {
        var orderId = envelope.Read<StockReserved>().OrderId;
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == orderId, ct);
        if (order is null) return;                          // not one of ours
        if (order.Status != OrderStatus.Placed) return;    // already handled (idempotent)

        if (await payments.ChargeAsync(order.Id, order.Total, ct))
        {
            order.Status = OrderStatus.Confirmed;
            await db.SaveChangesAsync(ct);
            await bus.PublishAsync(Envelope.For(new OrderConfirmed(order.Id)), ct);
        }
        else
        {
            order.Status = OrderStatus.Rejected;
            order.RejectionReason = "Payment declined";
            await db.SaveChangesAsync(ct);
            await bus.PublishAsync(Envelope.For(new ReleaseStock(order.Id)), ct);   // compensate
        }
    }

    public async Task OnStockReservationFailedAsync(Envelope envelope, CancellationToken ct)
    {
        var failed = envelope.Read<StockReservationFailed>();
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == failed.OrderId, ct);
        if (order is null || order.Status != OrderStatus.Placed) return;
        order.Status = OrderStatus.Rejected;
        order.RejectionReason = failed.Reason;
        await db.SaveChangesAsync(ct);
    }
}
