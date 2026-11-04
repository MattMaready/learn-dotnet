using Contoso.Ordering.Domain;
using Contoso.SharedKernel;

namespace Contoso.Ordering.Application;

// Exercise 1: use cases in the Clean Architecture style. They depend only on ports.

public sealed record PlaceOrderCommand(IReadOnlyList<NewLine> Lines);

public sealed class PlaceOrderHandler(IOrderRepository orders, ICurrentCustomer customer, TimeProvider time)
{
    public async Task<Result<Order>> HandleAsync(PlaceOrderCommand command, CancellationToken ct)
    {
        var result = Order.Place(customer.Id, command.Lines, time.GetUtcNow());
        if (!result.IsSuccess) return result;

        orders.Add(result.Value);
        await orders.SaveChangesAsync(ct);   // the OrderPlaced event goes to the outbox in the same transaction
        return result;
    }
}

public sealed record CancelOrderCommand(OrderId OrderId, string Reason);

public sealed class CancelOrderHandler(IOrderRepository orders, ICurrentCustomer customer, TimeProvider time)
{
    public async Task<Result<Unit>> HandleAsync(CancelOrderCommand command, CancellationToken ct)
    {
        var order = await orders.GetAsync(command.OrderId, ct);

        // Someone else's order looks exactly like a missing one: no IDOR, no information leak.
        if (order is null || order.CustomerId != customer.Id) return OrderErrors.NotFound(command.OrderId);

        var result = order.Cancel(command.Reason, time.GetUtcNow());
        if (!result.IsSuccess) return result;

        await orders.SaveChangesAsync(ct);
        return result;
    }
}

public sealed class GetOrderHandler(IOrderRepository orders, ICurrentCustomer customer)
{
    public async Task<Result<Order>> HandleAsync(OrderId id, CancellationToken ct)
    {
        var order = await orders.GetAsync(id, ct);
        return order is not null && order.CustomerId == customer.Id ? order : OrderErrors.NotFound(id);
    }
}
