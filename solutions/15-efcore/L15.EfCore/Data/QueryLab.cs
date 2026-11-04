using L15.EfCore.Model;
using Microsoft.EntityFrameworkCore;

namespace L15.EfCore.Data;

public sealed record CustomerSpend(Guid CustomerId, string Name, decimal Total);
public sealed record OrderSummary(Guid OrderId, string CustomerName, DateTimeOffset PlacedAt, int LineCount);
public sealed record CustomerRef(Guid Id, string Name, string Email);

// Exercise 3: each query runs as ONE SQL statement. Call ToQueryString() on any of the
// IQueryable versions to see the SQL (Program.cs prints them).
public static class QueryLab
{
    // Top 10 customers by total spend in the last 90 days.
    // Gotcha: EF can't sort by a property of a record created with a CONSTRUCTOR inside Select
    // (it can't see that x.Total maps back to the Sum expression). So sort on an anonymous type
    // first, and build the record last.
    public static IQueryable<CustomerSpend> TopCustomers(OrdersDbContext db, DateTimeOffset now)
    {
        var since = now.AddDays(-90);
        return db.Customers
            .Select(c => new
            {
                c.Id,
                c.FullName,
                Total = c.Orders
                    .Where(o => o.PlacedAt >= since && o.Status != OrderStatus.Cancelled)
                    .SelectMany(o => o.Lines)
                    .Sum(l => l.UnitPrice * l.Quantity),
            })
            .OrderByDescending(x => x.Total)
            .Take(10)
            .Select(x => new CustomerSpend(x.Id, x.FullName, x.Total));
    }

    // Orders with more than 5 lines.
    public static IQueryable<OrderSummary> BigOrders(OrdersDbContext db) =>
        db.Orders
            .Where(o => o.Lines.Count > 5)
            .OrderByDescending(o => o.PlacedAt)
            .Select(o => new OrderSummary(o.Id, o.Customer.FullName, o.PlacedAt, o.Lines.Count));

    // Customers with no orders.
    public static IQueryable<CustomerRef> CustomersWithoutOrders(OrdersDbContext db) =>
        db.Customers
            .Where(c => !c.Orders.Any())
            .OrderBy(c => c.FullName)
            .Select(c => new CustomerRef(c.Id, c.FullName, c.Email));

    // Exercise 4, the BAD way: 1 query for orders + 1 query per order (N+1).
    public static async Task<List<string>> CustomerNamesNPlusOne(OrdersDbContext db, int take, CancellationToken ct = default)
    {
        var names = new List<string>();
        var orders = await db.Orders.AsNoTracking().OrderBy(o => o.Id).Take(take).ToListAsync(ct);
        foreach (var o in orders)
        {
            var customer = await db.Customers.AsNoTracking().SingleAsync(c => c.Id == o.CustomerId, ct);
            names.Add(customer.FullName);
        }
        return names;
    }

    // Exercise 4, the GOOD way: one query with a projection.
    public static Task<List<string>> CustomerNamesProjected(OrdersDbContext db, int take, CancellationToken ct = default) =>
        db.Orders.OrderBy(o => o.Id).Take(take).Select(o => o.Customer.FullName).ToListAsync(ct);

    // Exercise 6: set-based update, one UPDATE statement, nothing loaded into memory.
    public static Task<int> CancelStalePendingOrders(OrdersDbContext db, DateTimeOffset now, CancellationToken ct = default)
    {
        var cutoff = now.AddDays(-30);
        return db.Orders
            .Where(o => o.Status == OrderStatus.Pending && o.PlacedAt < cutoff)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Cancelled), ct);
    }

    // Exercise 6, for comparison: load, modify, save. One SELECT, then batched UPDATEs.
    public static async Task<int> CancelStalePendingOrdersTracked(OrdersDbContext db, DateTimeOffset now, CancellationToken ct = default)
    {
        var cutoff = now.AddDays(-30);
        var stale = await db.Orders.Where(o => o.Status == OrderStatus.Pending && o.PlacedAt < cutoff).ToListAsync(ct);
        foreach (var o in stale) o.Status = OrderStatus.Cancelled;
        await db.SaveChangesAsync(ct);
        return stale.Count;
    }
}
