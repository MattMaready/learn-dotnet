using System.ComponentModel.DataAnnotations;
using Contoso.Ordering.Domain;

namespace Contoso.Ordering.Api.Features.Orders;

public sealed record PlaceOrderRequest([Required, MinLength(1)] IReadOnlyList<PlaceOrderLine> Lines);
public sealed record PlaceOrderLine([Required, StringLength(50)] string Sku, [Range(1, 1000)] int Quantity, [Range(0.01, 1_000_000)] decimal UnitPrice, [Required, StringLength(3, MinimumLength = 3)] string Currency);
public sealed record CancelOrderRequest([Required, StringLength(500)] string Reason);
public sealed record AddNoteRequest([Required, StringLength(Order.MaxNoteLength)] string Text);

public sealed record OrderLineResponse(string Sku, int Quantity, decimal UnitPrice);
public sealed record OrderNoteResponse(string Text, string Author, DateTimeOffset CreatedAt);
public sealed record OrderResponse(Guid Id, string Status, decimal Total, string Currency, DateTimeOffset PlacedAt,
    IReadOnlyList<OrderLineResponse> Lines, IReadOnlyList<OrderNoteResponse> Notes);

public static class OrderMapping
{
    public static OrderResponse ToResponse(this Order o) => new(
        o.Id.Value, o.Status.ToString(), o.Total.Amount, o.Total.Currency, o.PlacedAt,
        [.. o.Lines.Select(l => new OrderLineResponse(l.Sku, l.Quantity, l.Price.Amount))],
        [.. o.Notes.Select(n => new OrderNoteResponse(n.Text, n.Author, n.CreatedAt))]);
}
