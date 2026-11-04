using Contoso.Ordering.Domain;

namespace Contoso.Ordering.Application;

// Ports: what the application needs from the outside world. Infrastructure implements them.

// An aggregate-specific repository (not a generic IRepository<T>).
public interface IOrderRepository
{
    Task<Order?> GetAsync(OrderId id, CancellationToken ct);
    void Add(Order order);
    Task SaveChangesAsync(CancellationToken ct);   // one transaction: aggregate + outbox
}

public interface ICurrentCustomer
{
    CustomerId Id { get; }
}

// Exercise 5: the read side (CQRS). Implemented with Dapper in Infrastructure.
public sealed class OrderHistoryRow
{
    public string Id { get; set; } = "";
    public long PlacedAtUnixMs { get; set; }
    public string Status { get; set; } = "";
    public double Total { get; set; }
    public string Currency { get; set; } = "";
    public long LineCount { get; set; }
    public long NoteCount { get; set; }
}

public interface IOrderHistoryQuery
{
    Task<IReadOnlyList<OrderHistoryRow>> ForCustomerAsync(CustomerId customerId, int take, CancellationToken ct);
}
