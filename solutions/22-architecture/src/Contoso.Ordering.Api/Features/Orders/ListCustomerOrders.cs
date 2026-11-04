using Contoso.Ordering.Application;
using Contoso.Ordering.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Contoso.Ordering.Api.Features.Orders;

// Exercise 2: vertical slice for a read. Projects straight from the DbContext to what the
// screen needs; no aggregate is loaded and nothing is tracked.
public static class ListCustomerOrders
{
    public sealed record Item(Guid Id, string Status, DateTimeOffset PlacedAt, int LineCount);

    public static void Map(RouteGroupBuilder orders) => orders.MapGet("/", Handle);

    private static async Task<IResult> Handle(ICurrentCustomer customer, OrderingDbContext db, CancellationToken ct, int take = 20)
    {
        var customerId = customer.Id;
        var rows = await db.Orders
            .Where(o => o.CustomerId == customerId)
            .OrderByDescending(o => o.PlacedAt)
            .Take(Math.Clamp(take, 1, 100))
            .Select(o => new { o.Id, o.Status, o.PlacedAt, LineCount = o.Lines.Count })
            .ToListAsync(ct);

        return TypedResults.Ok(rows.Select(r => new Item(r.Id.Value, r.Status.ToString(), r.PlacedAt, r.LineCount)).ToList());
    }
}

// Exercise 5: the same kind of read through the Dapper-based query port.
public static class OrderHistory
{
    public static void Map(RouteGroupBuilder orders) =>
        orders.MapGet("/history", async (ICurrentCustomer customer, IOrderHistoryQuery query, CancellationToken ct) =>
            TypedResults.Ok(await query.ForCustomerAsync(customer.Id, 50, ct)));
}
