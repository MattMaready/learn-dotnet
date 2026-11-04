using Contoso.Ordering.Api.Common;
using Contoso.Ordering.Domain;
using Contoso.Ordering.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Contoso.Ordering.Api.Features.Orders;

// Exercise 2: a VERTICAL SLICE. Endpoint, handler and data access for one use case in one file,
// using the DbContext directly. The business rule (can it ship?) still lives in the aggregate.
public static class ShipOrder
{
    public const string WarehouseRole = "Warehouse";

    public static void Map(RouteGroupBuilder orders) =>
        orders.MapPost("/{id:guid}/ship", Handle).RequireAuthorization(p => p.RequireRole(WarehouseRole));

    private static async Task<IResult> Handle(Guid id, OrderingDbContext db, TimeProvider time, CancellationToken ct)
    {
        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == new OrderId(id), ct);
        if (order is null) return OrderErrors.NotFound(new OrderId(id)).ToProblem();

        var result = order.Ship(time.GetUtcNow());
        if (!result.IsSuccess) return result.Error!.Value.ToProblem();

        await db.SaveChangesAsync(ct);   // the interceptor writes OrderShipped to the outbox
        return TypedResults.NoContent();
    }
}
