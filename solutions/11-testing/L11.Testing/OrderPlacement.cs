using Microsoft.Extensions.Logging;

namespace L11.Testing;

public sealed record PlacedOrder(Guid Id, string CustomerEmail, decimal Total);

public abstract record PaymentResult
{
    public sealed record Approved(string TransactionId) : PaymentResult;
    public sealed record Declined(string Reason) : PaymentResult;
}

public interface IPaymentGateway
{
    Task<PaymentResult> ChargeAsync(Guid orderId, decimal amount, CancellationToken ct);
}

public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken ct);
}

public interface IOrderRepository
{
    Task AddAsync(PlacedOrder order, CancellationToken ct);
    Task<PlacedOrder?> FindAsync(Guid id, CancellationToken ct);
}

public enum PlaceOrderOutcome { Placed, PaymentDeclined }

// Exercise 3: the service under test.
public sealed class OrderPlacementService(
    IPaymentGateway payments,
    IEmailSender email,
    IOrderRepository orders,
    ILogger<OrderPlacementService> logger)
{
    public async Task<PlaceOrderOutcome> PlaceAsync(PlacedOrder order, CancellationToken ct = default)
    {
        var payment = await payments.ChargeAsync(order.Id, order.Total, ct);
        if (payment is PaymentResult.Declined declined)
        {
            logger.LogInformation("Payment declined for order {OrderId}: {Reason}", order.Id, declined.Reason);
            return PlaceOrderOutcome.PaymentDeclined;
        }

        await orders.AddAsync(order, ct);

        try
        {
            await email.SendAsync(order.CustomerEmail, "Order confirmed", $"Your order {order.Id} is confirmed.", ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The order is already paid and saved. A failed email must not undo that.
            logger.LogWarning(ex, "Confirmation email failed for order {OrderId}", order.Id);
        }

        return PlaceOrderOutcome.Placed;
    }
}

// Exercise 4: a hand-written fake. It behaves like a real repository, in memory.
public sealed class InMemoryOrderRepository : IOrderRepository
{
    private readonly Dictionary<Guid, PlacedOrder> _orders = [];

    public IReadOnlyCollection<PlacedOrder> All => _orders.Values;

    public Task AddAsync(PlacedOrder order, CancellationToken ct)
    {
        _orders[order.Id] = order;
        return Task.CompletedTask;
    }

    public Task<PlacedOrder?> FindAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(_orders.GetValueOrDefault(id));
}
