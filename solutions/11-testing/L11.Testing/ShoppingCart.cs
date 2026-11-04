namespace L11.Testing;

public sealed record CartLine(string Sku, decimal UnitPrice, int Quantity)
{
    public decimal Total => UnitPrice * Quantity;
}

// A coupon is either a percentage off or a fixed amount off.
public abstract record Coupon(string Code);
public sealed record PercentageCoupon(string Code, decimal Percent) : Coupon(Code);
public sealed record FixedAmountCoupon(string Code, decimal Amount) : Coupon(Code);

// Exercise 1: the cart from the lesson plus Remove and ApplyCoupon.
public sealed class ShoppingCart
{
    private readonly Dictionary<string, CartLine> _lines = [];

    public IReadOnlyCollection<CartLine> Lines => _lines.Values;
    public Coupon? Coupon { get; private set; }
    public decimal Subtotal => _lines.Values.Sum(l => l.Total);

    public decimal Discount => Coupon switch
    {
        null => 0m,
        PercentageCoupon p => Math.Round(Subtotal * p.Percent / 100m, 2),
        FixedAmountCoupon f => Math.Min(f.Amount, Subtotal),   // never more than the subtotal
        _ => 0m
    };

    public decimal Total => Subtotal - Discount;   // never below zero, because Discount <= Subtotal

    public void Add(string sku, decimal unitPrice, int quantity = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sku);
        ArgumentOutOfRangeException.ThrowIfNegative(unitPrice);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        _lines[sku] = _lines.TryGetValue(sku, out var existing)
            ? existing with { Quantity = existing.Quantity + quantity }
            : new CartLine(sku, unitPrice, quantity);
    }

    public bool Remove(string sku) => _lines.Remove(sku);

    public void ApplyCoupon(Coupon coupon)
    {
        ArgumentNullException.ThrowIfNull(coupon);
        switch (coupon)
        {
            case PercentageCoupon { Percent: <= 0 or > 100 }:
                throw new ArgumentOutOfRangeException(nameof(coupon), "Percentage must be between 0 and 100");
            case FixedAmountCoupon { Amount: <= 0 }:
                throw new ArgumentOutOfRangeException(nameof(coupon), "Amount must be positive");
        }
        Coupon = coupon;
    }
}
