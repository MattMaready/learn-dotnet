namespace L16.Advanced.Domain;

// ---------- Exercise 1: optimistic concurrency ----------
public sealed class Product
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public required string Name { get; set; }
    public decimal Price { get; set; }

    // SQL Server would use a rowversion column that the database updates by itself.
    // SQLite has no such thing, so we use a Guid that AppDbContext changes on every save.
    public Guid Version { get; set; } = Guid.NewGuid();
}

// ---------- Exercises 2 and 3: auditing, soft delete, multi-tenancy ----------
public interface IAuditable
{
    DateTimeOffset CreatedAt { get; set; }
    string? CreatedBy { get; set; }
    DateTimeOffset? ModifiedAt { get; set; }
    string? ModifiedBy { get; set; }
}

public interface ISoftDelete
{
    bool IsDeleted { get; set; }
    DateTimeOffset? DeletedAt { get; set; }
}

public interface ITenantOwned
{
    string TenantId { get; }
}

public sealed class Invoice : IAuditable, ISoftDelete, ITenantOwned
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public required string TenantId { get; init; }
    public required string Number { get; set; }
    public decimal Amount { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAt { get; set; }
    public string? ModifiedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}

// ---------- Exercise 4: a rich domain model ----------
public sealed record Money(decimal Amount, string Currency)
{
    public static Money Zero(string currency) => new(0, currency);

    public static Money operator +(Money a, Money b) =>
        a.Currency == b.Currency ? a with { Amount = a.Amount + b.Amount } : throw new InvalidOperationException("Currency mismatch");

    public Money Times(int quantity) => this with { Amount = Amount * quantity };
}

public sealed record ShippingAddress(string Street, string City, string PostalCode, string Country);

public enum OrderStatus { Draft, Placed, Shipped, Cancelled }

public sealed class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public sealed class Order
{
    private readonly List<OrderLine> _lines = [];

    private Order() { }   // for EF

    public Order(Guid customerId, ShippingAddress address, DateTimeOffset placedAt)
    {
        CustomerId = customerId;
        ShippingAddress = address;
        PlacedAt = placedAt;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid CustomerId { get; private set; }
    public DateTimeOffset PlacedAt { get; private set; }
    public OrderStatus Status { get; private set; } = OrderStatus.Draft;
    public ShippingAddress ShippingAddress { get; private set; } = null!;
    public IReadOnlyList<OrderLine> Lines => _lines;

    public Money Total() => _lines.Count == 0
        ? Money.Zero("USD")
        : _lines.Select(l => l.Subtotal).Aggregate((a, b) => a + b);

    public void AddLine(string sku, int quantity, Money price)
    {
        if (Status != OrderStatus.Draft) throw new DomainException("order.locked", "Order can no longer be changed");
        if (quantity <= 0) throw new DomainException("order.quantity", "Quantity must be positive");
        if (_lines.Count > 0 && _lines[0].Price.Currency != price.Currency)
            throw new DomainException("order.currency", "All lines must use the same currency");
        _lines.Add(new OrderLine(sku, quantity, price));
    }

    public void Place()
    {
        if (_lines.Count == 0) throw new DomainException("order.empty", "Cannot place an empty order");
        Status = OrderStatus.Placed;
    }

    public void MarkShipped() => Status = OrderStatus.Shipped;
}

public sealed class OrderLine
{
    private OrderLine() { }   // for EF

    public OrderLine(string sku, int quantity, Money price) => (Sku, Quantity, Price) = (sku, quantity, price);

    public int Id { get; private set; }
    public string Sku { get; private set; } = "";
    public int Quantity { get; private set; }
    public Money Price { get; private set; } = null!;
    public Money Subtotal => Price.Times(Quantity);
}
