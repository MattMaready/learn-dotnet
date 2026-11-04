using Contoso.Ordering.Domain;

namespace Contoso.Ordering.Domain.Tests;

// Exercise 3: every rule tested without a database, a web server or a mock.
public class OrderTests
{
    private static readonly CustomerId Customer = new(Guid.NewGuid());
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private static NewLine Line(decimal price = 10m, string currency = "USD", int qty = 1) => new("SKU", qty, new Money(price, currency));

    private static Order PlacedOrder() => Order.Place(Customer, [Line(10m, qty: 2), Line(5m)], Now).Value;

    [Fact]
    public void Place_ComputesTotal_AndRaisesOrderPlaced()
    {
        var order = PlacedOrder();

        order.Total.ShouldBe(new Money(25m, "USD"));
        order.Status.ShouldBe(OrderStatus.Placed);
        order.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<OrderPlaced>().Total.ShouldBe(order.Total);
    }

    [Fact]
    public void Place_NoLines_Fails() =>
        Order.Place(Customer, [], Now).Error.ShouldBe(OrderErrors.Empty);

    [Fact]
    public void Place_MoreThan50Lines_Fails() =>
        Order.Place(Customer, Enumerable.Repeat(Line(), Order.MaxLines + 1).ToList(), Now).Error.ShouldBe(OrderErrors.TooManyLines);

    [Fact]
    public void Place_Exactly50Lines_Succeeds() =>
        Order.Place(Customer, Enumerable.Repeat(Line(), Order.MaxLines).ToList(), Now).IsSuccess.ShouldBeTrue();

    [Fact]
    public void Place_MixedCurrencies_Fails() =>
        Order.Place(Customer, [Line(currency: "USD"), Line(currency: "EUR")], Now).Error.ShouldBe(OrderErrors.MixedCurrencies);

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 0)]
    public void Place_NonPositiveQuantityOrPrice_Fails(int qty, decimal price) =>
        Order.Place(Customer, [Line(price, qty: qty)], Now).Error.ShouldBe(OrderErrors.InvalidLine);

    [Fact]
    public void Cancel_RaisesEvent_AndIsIdempotent()
    {
        var order = PlacedOrder();
        order.ClearDomainEvents();

        order.Cancel("changed mind", Now).IsSuccess.ShouldBeTrue();
        order.Cancel("changed mind again", Now).IsSuccess.ShouldBeTrue();   // no error the second time

        order.Status.ShouldBe(OrderStatus.Cancelled);
        order.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<OrderCancelled>();   // ...and no second event
    }

    [Fact]
    public void Cancel_AfterShipping_Fails()
    {
        var order = PlacedOrder();
        order.Ship(Now);

        order.Cancel("too late", Now).Error.ShouldBe(OrderErrors.AlreadyShipped);
        order.Status.ShouldBe(OrderStatus.Shipped);
    }

    [Fact]
    public void Ship_Cancelled_Fails()
    {
        var order = PlacedOrder();
        order.Cancel("x", Now);

        order.Ship(Now).Error!.Value.Code.ShouldBe("order.conflict.cannot_ship");
    }

    [Fact]
    public void AddNote_ValidatesLength()
    {
        var order = PlacedOrder();

        order.AddNote(new string('x', Order.MaxNoteLength + 1), "ada", Now).Error.ShouldBe(OrderErrors.NoteTooLong);
        order.AddNote("   ", "ada", Now).Error.ShouldBe(OrderErrors.EmptyNote);
        order.AddNote("  ring the bell ", "ada", Now).IsSuccess.ShouldBeTrue();

        order.Notes.ShouldHaveSingleItem().Text.ShouldBe("ring the bell");
    }

    [Fact]
    public void Money_RefusesToAddDifferentCurrencies() =>
        Should.Throw<InvalidOperationException>(() => new Money(1, "USD") + new Money(1, "EUR"));
}
