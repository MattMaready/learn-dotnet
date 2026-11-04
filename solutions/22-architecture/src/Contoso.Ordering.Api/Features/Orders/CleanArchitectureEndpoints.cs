using Contoso.Ordering.Api.Common;
using Contoso.Ordering.Application;
using Contoso.Ordering.Domain;

namespace Contoso.Ordering.Api.Features.Orders;

// Exercise 1: endpoints that delegate to Application-layer use cases (Clean Architecture style).
// The endpoint only translates HTTP <-> use case; the rules live in the domain.
public static class CleanArchitectureEndpoints
{
    public static void MapCleanArchitectureEndpoints(this RouteGroupBuilder orders)
    {
        orders.MapPost("/", async (PlaceOrderRequest request, PlaceOrderHandler handler, CancellationToken ct) =>
        {
            var lines = request.Lines.Select(l => new NewLine(l.Sku, l.Quantity, new Money(l.UnitPrice, l.Currency.ToUpperInvariant()))).ToList();
            var result = await handler.HandleAsync(new PlaceOrderCommand(lines), ct);
            return result.Match(
                order => TypedResults.Created($"/orders/{order.Id}", order.ToResponse()),
                error => error.ToProblem());
        });

        orders.MapGet("/{id:guid}", async (Guid id, GetOrderHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new OrderId(id), ct)).Match(
                order => TypedResults.Ok(order.ToResponse()),
                error => error.ToProblem()));

        orders.MapPost("/{id:guid}/cancel", async (Guid id, CancelOrderRequest request, CancelOrderHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CancelOrderCommand(new OrderId(id), request.Reason), ct)).Match(
                _ => TypedResults.NoContent(),
                error => error.ToProblem()));
    }
}
