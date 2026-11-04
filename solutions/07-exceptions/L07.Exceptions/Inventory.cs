namespace L07.Exceptions;

public class DomainException : Exception
{
    public DomainException() : this("domain.error", "A business rule was violated") { }
    public DomainException(string message) : this("domain.error", message) { }
    public DomainException(string message, Exception innerException) : base(message, innerException) => Code = "domain.error";

    public DomainException(string code, string message, Exception? inner = null) : base(message, inner) => Code = code;

    public string Code { get; }
}

// Exercise 2: a custom exception that carries structured data.
public sealed class InsufficientStockException : DomainException
{
    public InsufficientStockException() : this("unknown", 0, 0) { }
    public InsufficientStockException(string message) : base("stock.insufficient", message) => Sku = "unknown";
    public InsufficientStockException(string message, Exception innerException)
        : base("stock.insufficient", message, innerException) => Sku = "unknown";

    public InsufficientStockException(string sku, int requested, int available)
        : base("stock.insufficient", $"Requested {requested} of {sku} but only {available} available")
    {
        Sku = sku;
        Requested = requested;
        Available = available;
    }

    public string Sku { get; }
    public int Requested { get; }
    public int Available { get; }
}

public sealed class Inventory
{
    private readonly Dictionary<string, int> _stock = new(StringComparer.OrdinalIgnoreCase);

    public void Receive(string sku, int quantity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sku);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        _stock[sku] = _stock.GetValueOrDefault(sku) + quantity;
    }

    public int OnHand(string sku) => _stock.GetValueOrDefault(sku);

    public void Take(string sku, int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        int available = OnHand(sku);
        if (quantity > available) throw new InsufficientStockException(sku, quantity, available);
        _stock[sku] = available - quantity;
    }
}

public static class OrderDesk
{
    // Catch ONLY the exception we know how to handle; let anything else propagate.
    public static int TakeOrPartial(Inventory inventory, string sku, int quantity)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        try
        {
            inventory.Take(sku, quantity);
            return quantity;
        }
        catch (InsufficientStockException ex) when (ex.Available > 0)
        {
            inventory.Take(sku, ex.Available);   // offer what's left instead
            return ex.Available;
        }
    }
}
