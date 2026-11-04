using Contoso.SharedKernel;

namespace Contoso.Ordering.Domain;

public enum OrderStatus { Placed, Shipped, Delivered, Cancelled }

public sealed record NewLine(string Sku, int Quantity, Money Price);

public sealed record OrderPlaced(OrderId OrderId, CustomerId CustomerId, Money Total, DateTimeOffset OccurredAt) : IDomainEvent;
public sealed record OrderCancelled(OrderId OrderId, string Reason, DateTimeOffset OccurredAt) : IDomainEvent;
public sealed record OrderShipped(OrderId OrderId, DateTimeOffset OccurredAt) : IDomainEvent;

// Exercise 3: a rich aggregate. All state changes go through methods that enforce the rules,
// so an Order can never be in an invalid state. No public setters.
public sealed class Order : AggregateRoot<OrderId>
{
    public const int MaxLines = 50;
    public const int MaxNoteLength = 500;

    private readonly List<OrderLine> _lines = [];
    private readonly List<OrderNote> _notes = [];

    private Order() { }   // for EF Core

    public CustomerId CustomerId { get; private set; }
    public OrderStatus Status { get; private set; }
    public DateTimeOffset PlacedAt { get; private set; }
    public Money Total { get; private set; } = Money.Zero("USD");
    public string? CancellationReason { get; private set; }
    public IReadOnlyList<OrderLine> Lines => _lines;
    public IReadOnlyList<OrderNote> Notes => _notes;

    public static Result<Order> Place(CustomerId customerId, IReadOnlyCollection<NewLine> lines, DateTimeOffset now)
    {
        if (lines.Count == 0) return OrderErrors.Empty;
        if (lines.Count > MaxLines) return OrderErrors.TooManyLines;
        if (lines.Select(l => l.Price.Currency).Distinct().Count() > 1) return OrderErrors.MixedCurrencies;
        if (lines.Any(l => l.Quantity <= 0 || l.Price.Amount <= 0)) return OrderErrors.InvalidLine;

        var order = new Order
        {
            Id = OrderId.New(),
            CustomerId = customerId,
            Status = OrderStatus.Placed,
            PlacedAt = now,
        };
        foreach (var l in lines) order._lines.Add(new OrderLine(l.Sku, l.Quantity, l.Price));
        order.Total = order._lines.Select(l => l.Subtotal).Aggregate((a, b) => a + b);

        order.Raise(new OrderPlaced(order.Id, customerId, order.Total, now));
        return order;
    }

    public Result<Unit> Cancel(string reason, DateTimeOffset now)
    {
        if (Status is OrderStatus.Shipped or OrderStatus.Delivered) return OrderErrors.AlreadyShipped;
        if (Status == OrderStatus.Cancelled) return Unit.Value;   // idempotent: cancelling twice is fine

        Status = OrderStatus.Cancelled;
        CancellationReason = reason;
        Raise(new OrderCancelled(Id, reason, now));
        return Unit.Value;
    }

    public Result<Unit> Ship(DateTimeOffset now)
    {
        if (Status != OrderStatus.Placed) return OrderErrors.CannotShip(Status);
        Status = OrderStatus.Shipped;
        Raise(new OrderShipped(Id, now));
        return Unit.Value;
    }

    public Result<Unit> AddNote(string text, string author, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(text)) return OrderErrors.EmptyNote;
        if (text.Length > MaxNoteLength) return OrderErrors.NoteTooLong;
        _notes.Add(new OrderNote(text.Trim(), author, now));
        return Unit.Value;
    }
}

public sealed class OrderLine
{
    private OrderLine() { }   // for EF Core

    internal OrderLine(string sku, int quantity, Money price) => (Sku, Quantity, Price) = (sku, quantity, price);

    public int Id { get; private set; }
    public string Sku { get; private set; } = "";
    public int Quantity { get; private set; }
    public Money Price { get; private set; } = null!;
    public Money Subtotal => Price.Times(Quantity);
}

public sealed class OrderNote
{
    private OrderNote() { }   // for EF Core

    internal OrderNote(string text, string author, DateTimeOffset createdAt) => (Text, Author, CreatedAt) = (text, author, createdAt);

    public int Id { get; private set; }
    public string Text { get; private set; } = "";
    public string Author { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
}

public static class OrderErrors
{
    public static readonly Error Empty = new("order.validation.empty", "An order needs at least one line");
    public static readonly Error TooManyLines = new("order.validation.too_many_lines", $"An order can have at most {Order.MaxLines} lines");
    public static readonly Error MixedCurrencies = new("order.validation.mixed_currencies", "All lines must use the same currency");
    public static readonly Error InvalidLine = new("order.validation.invalid_line", "Quantities and prices must be positive");
    public static readonly Error AlreadyShipped = new("order.conflict.already_shipped", "The order has already shipped");
    public static readonly Error EmptyNote = new("order.validation.empty_note", "A note can't be empty");
    public static readonly Error NoteTooLong = new("order.validation.note_too_long", $"Notes can be at most {Order.MaxNoteLength} characters");
    public static Error NotFound(OrderId id) => new("order.not_found", $"Order {id} was not found");
    public static Error CannotShip(OrderStatus status) => new("order.conflict.cannot_ship", $"An order that is {status} can't be shipped");
}
