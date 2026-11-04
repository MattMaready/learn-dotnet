namespace L15.EfCore.Model;

public sealed class Customer
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public required string FullName { get; set; }
    public required string Email { get; set; }
    public List<Order> Orders { get; } = [];
}

public sealed class Order
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public DateTimeOffset PlacedAt { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public List<OrderLine> Lines { get; } = [];
    public decimal Total => Lines.Sum(l => l.UnitPrice * l.Quantity);   // computed, not stored
}

public sealed class OrderLine
{
    public int Id { get; private set; }
    public Guid OrderId { get; set; }
    public required string Sku { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public enum OrderStatus { Pending, Paid, Shipped, Cancelled }
