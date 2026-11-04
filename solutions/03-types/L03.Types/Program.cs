using L03.Types.Lending;
using L03.Types.Payroll;
using L03.Types.Shapes;
using L03.Types.ValueObjects;

Console.WriteLine("== Library ==");
var library = new Library();
library.AddBook(new Book("978-0134685991", "Effective Java", "Joshua Bloch", 2018), copies: 2);
var ada = library.AddMember("Ada");
library.Borrow(ada.Id, "978-0134685991");
Console.WriteLine($"Ada has {ada.Borrowed.Count} book(s); copies left: {library.Available("978-0134685991")}");

Console.WriteLine();
Console.WriteLine("== Shapes ==");
List<IShape> shapes = [new Circle(1), new Rectangle(2, 3), new Square(2), new Triangle(3, 4, 5)];
foreach (var s in shapes) Console.WriteLine(s.Describe());

Console.WriteLine();
Console.WriteLine("== Email value object ==");
var e1 = EmailAddress.Create("Ada@Example.com");
var e2 = EmailAddress.Create(" ada@example.com ");
Console.WriteLine($"{e1} == {e2}: {e1 == e2}");
Console.WriteLine($"Invalid input gives null: {EmailAddress.Create("not-an-email") is null}");

Console.WriteLine();
Console.WriteLine("== Payroll ==");
List<IPayable> payees =
[
    new SalariedEmployee("Ann", 60_000),
    new Manager("Bo", 90_000, 12_000),
    new HourlyEmployee("Cy", 30, 170),
    new Contractor("Di", 4_500),
];
foreach (var p in payees) Console.WriteLine($"{p.Name,-4} {p.MonthlyPay(),10:C}");
Console.WriteLine($"Total: {PayrollCalculator.Total(payees):C}");
