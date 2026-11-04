using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace L18.Portal.Data;

// A grid row. A class with init properties (not a positional record) so EF can sort by
// its properties when QuickGrid applies sorting (see the Lesson 15 gotcha).
public sealed class OrderRow
{
    public int Id { get; init; }
    public string CustomerName { get; init; } = "";
    public DateTime PlacedAt { get; init; }
    public OrderStatus Status { get; init; }
    public decimal Total { get; init; }
}

public sealed record NewOrderLine(string Sku, int Quantity, decimal UnitPrice);

public sealed class NotAllowedException(string message) : Exception(message);

// Blazor Server circuits live much longer than an HTTP request, so a single injected DbContext
// would be shared across many user actions and could be used concurrently. Instead, create a
// short-lived context per operation with IDbContextFactory.
public sealed class OrderService(IDbContextFactory<PortalDbContext> factory)
{
    public const string AdminRole = "OrderAdmin";

    public async Task<(IReadOnlyList<OrderRow> Items, int Total)> PageAsync(
        Func<IQueryable<OrderRow>, IQueryable<OrderRow>> applySorting, int skip, int take, string? customerFilter, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var query = db.Orders.AsNoTracking()
            .Where(o => customerFilter == null || o.CustomerName.Contains(customerFilter))
            .Select(o => new OrderRow
            {
                Id = o.Id,
                CustomerName = o.CustomerName,
                PlacedAt = o.PlacedAt,
                Status = o.Status,
                Total = o.Lines.Sum(l => l.UnitPrice * l.Quantity),
            });

        var total = await query.CountAsync(ct);
        var items = await applySorting(query).Skip(skip).Take(take).ToListAsync(ct);
        return (items, total);
    }

    public async Task<int> CreateAsync(string customerName, IReadOnlyList<NewOrderLine> lines, CancellationToken ct = default)
    {
        if (lines.Count == 0) throw new ArgumentException("An order needs at least one line", nameof(lines));
        await using var db = await factory.CreateDbContextAsync(ct);
        var order = new Order
        {
            CustomerName = customerName,
            PlacedAt = DateTime.UtcNow,
            Lines = [.. lines.Select(l => new OrderLine { Sku = l.Sku, Quantity = l.Quantity, UnitPrice = l.UnitPrice })],
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        return order.Id;
    }

    // Exercise 4: the SERVER enforces the rule. Hiding the button in the UI is a convenience, not security.
    public async Task CancelAsync(int orderId, ClaimsPrincipal user, CancellationToken ct = default)
    {
        if (!user.IsInRole(AdminRole)) throw new NotAllowedException("Only order admins can cancel orders.");

        await using var db = await factory.CreateDbContextAsync(ct);
        var updated = await db.Orders
            .Where(o => o.Id == orderId && o.Status == OrderStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Cancelled), ct);
        if (updated == 0) throw new InvalidOperationException("Only pending orders can be cancelled.");
    }
}
