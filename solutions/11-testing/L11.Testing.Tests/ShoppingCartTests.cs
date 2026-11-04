namespace L11.Testing.Tests;

public class ShoppingCartTests
{
    [Fact]
    public void Add_NewSku_AddsLine()
    {
        var cart = new ShoppingCart();

        cart.Add("SKU-1", 10m, 2);

        cart.Lines.ShouldHaveSingleItem();
        cart.Subtotal.ShouldBe(20m);
    }

    [Fact]
    public void Add_ExistingSku_IncreasesQuantity()
    {
        var cart = new ShoppingCart();
        cart.Add("SKU-1", 10m, 1);

        cart.Add("SKU-1", 10m, 3);

        cart.Lines.Single().Quantity.ShouldBe(4);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Add_NonPositiveQuantity_Throws(int quantity) =>
        Should.Throw<ArgumentOutOfRangeException>(() => new ShoppingCart().Add("SKU-1", 10m, quantity));

    [Fact]
    public void Remove_ExistingSku_RemovesLine()
    {
        var cart = new ShoppingCart();
        cart.Add("SKU-1", 10m);

        cart.Remove("SKU-1").ShouldBeTrue();

        cart.Lines.ShouldBeEmpty();
    }

    [Fact]
    public void Remove_MissingSku_ReturnsFalse() => new ShoppingCart().Remove("nope").ShouldBeFalse();

    // MemberData: each row is (coupon, subtotal, expected total).
    public static TheoryData<Coupon, decimal, decimal> CouponCases => new()
    {
        { new PercentageCoupon("TEN", 10), 100m, 90m },
        { new PercentageCoupon("ALL", 100), 100m, 0m },
        { new FixedAmountCoupon("FIVE", 5), 100m, 95m },
        { new FixedAmountCoupon("BIG", 500), 100m, 0m },          // never below zero
        { new PercentageCoupon("THIRD", 33.333m), 10m, 6.67m },   // rounded to cents
    };

    [Theory]
    [MemberData(nameof(CouponCases))]
    public void ApplyCoupon_ComputesTotal(Coupon coupon, decimal subtotal, decimal expectedTotal)
    {
        var cart = new ShoppingCart();
        cart.Add("SKU-1", subtotal);

        cart.ApplyCoupon(coupon);

        cart.Total.ShouldBe(expectedTotal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void ApplyCoupon_InvalidPercentage_Throws(decimal percent) =>
        Should.Throw<ArgumentOutOfRangeException>(() => new ShoppingCart().ApplyCoupon(new PercentageCoupon("X", percent)));

    [Fact]
    public void ApplyCoupon_NonPositiveAmount_Throws() =>
        Should.Throw<ArgumentOutOfRangeException>(() => new ShoppingCart().ApplyCoupon(new FixedAmountCoupon("X", 0)));
}
