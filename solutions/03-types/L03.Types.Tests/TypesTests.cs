using L03.Types.Lending;
using L03.Types.Payroll;
using L03.Types.Shapes;
using L03.Types.ValueObjects;

namespace L03.Types.Tests;

public class LibraryTests
{
    private static readonly Book[] Books =
    [
        new("1", "A", "x", 2000), new("2", "B", "x", 2000), new("3", "C", "x", 2000), new("4", "D", "x", 2000)
    ];

    [Fact]
    public void Borrow_MoreThanThree_Throws()
    {
        var library = new Library();
        foreach (var b in Books) library.AddBook(b);
        var m = library.AddMember("Ada");

        for (int i = 0; i < 3; i++) library.Borrow(m.Id, Books[i].Isbn);

        Should.Throw<InvalidOperationException>(() => library.Borrow(m.Id, "4"));
        library.Available("4").ShouldBe(1);   // the failed borrow didn't consume a copy
    }

    [Fact]
    public void Borrow_NoCopiesLeft_Throws()
    {
        var library = new Library();
        library.AddBook(Books[0], copies: 1);
        var a = library.AddMember("Ada");
        var b = library.AddMember("Bo");
        library.Borrow(a.Id, "1");

        Should.Throw<InvalidOperationException>(() => library.Borrow(b.Id, "1"));
    }

    [Fact]
    public void Return_PutsCopyBack()
    {
        var library = new Library();
        library.AddBook(Books[0]);
        var a = library.AddMember("Ada");
        library.Borrow(a.Id, "1");

        library.Return(a.Id, "1");

        library.Available("1").ShouldBe(1);
        a.Borrowed.ShouldBeEmpty();
    }
}

public class ShapeTests
{
    [Fact]
    public void Triangle_345_HasArea6() => new Triangle(3, 4, 5).Area().ShouldBe(6, tolerance: 1e-9);

    [Fact]
    public void Triangle_Invalid_Throws() => Should.Throw<ArgumentException>(() => new Triangle(1, 2, 10));

    [Fact]
    public void Describe_UsesDefaultInterfaceMethod() =>
        ((IShape)new Square(2)).Describe().ShouldBe("Square: area 4.00, perimeter 8.00");
}

public class EmailAddressTests
{
    [Fact]
    public void SameValue_AreEqual() =>
        EmailAddress.Create("Ada@Example.com").ShouldBe(EmailAddress.Create("ada@example.com"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nope")]
    [InlineData("a@b@c")]
    public void Invalid_ReturnsNull(string? input) => EmailAddress.Create(input).ShouldBeNull();
}

public class PayrollTests
{
    [Fact]
    public void Total_IncludesContractors()
    {
        List<IPayable> payees = [new SalariedEmployee("Ann", 12_000), new Contractor("Di", 500)];
        PayrollCalculator.Total(payees).ShouldBe(1_500m);
    }

    [Fact]
    public void Hourly_PaysOvertime() =>
        new HourlyEmployee("Cy", 10, 170).MonthlyPay().ShouldBe(160 * 10 + 10 * 15);
}
