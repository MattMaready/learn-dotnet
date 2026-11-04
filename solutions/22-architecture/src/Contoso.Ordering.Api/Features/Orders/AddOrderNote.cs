using System.Security.Claims;
using Contoso.Ordering.Api.Common;
using Contoso.Ordering.Application;
using Contoso.Ordering.Domain;
using Contoso.Ordering.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Contoso.Ordering.Api.Features.Orders;

// Exercise 2: vertical slice. Customers can add notes to their own orders.
public static class AddOrderNote
{
    public static void Map(RouteGroupBuilder orders) => orders.MapPost("/{id:guid}/notes", Handle);

    private static async Task<IResult> Handle(Guid id, AddNoteRequest request, ClaimsPrincipal user,
        ICurrentCustomer customer, OrderingDbContext db, TimeProvider time, CancellationToken ct)
    {
        var orderId = new OrderId(id);
        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == orderId && o.CustomerId == customer.Id, ct);
        if (order is null) return OrderErrors.NotFound(orderId).ToProblem();

        var result = order.AddNote(request.Text, user.DisplayName(), time.GetUtcNow());
        if (!result.IsSuccess) return result.Error!.Value.ToProblem();

        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }
}
