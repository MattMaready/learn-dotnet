using L06.Functional;

Console.WriteLine("== Exercise 1: validation ==");
var errors = CustomerRegistrationRules.Validator.Validate(new CustomerRegistration("", "nope", 16, "short"));
foreach (var e in errors) Console.WriteLine($"  {e.Code}: {e.Message}");

Console.WriteLine();
Console.WriteLine("== Exercise 2: event bus ==");
var bus = new EventBus();
using (bus.Subscribe<string>(msg => Console.WriteLine($"  got: {msg}")))
{
    bus.Publish("first");
}
bus.Publish("second (nobody is listening any more)");

Console.WriteLine();
Console.WriteLine("== Exercise 3: Result-based lending ==");
var lending = new Lending();
lending.AddBook("isbn-1", 1);
var member = lending.AddMember();
var today = DateOnly.FromDateTime(DateTime.Today);
foreach (var attempt in new[] { "isbn-1", "isbn-1", "isbn-404" })
{
    var message = lending.Borrow(member, attempt, today).Match(
        loan => $"Borrowed {loan.Isbn}, due {loan.DueOn}",
        error => $"Failed: {error.Message}");
    Console.WriteLine($"  {message}");
}

Console.WriteLine();
Console.WriteLine("== Exercise 4: expression trees ==");
Console.WriteLine($"  {PropertyPath.PropertyName((Customer c) => c.Address.City)}");
Console.WriteLine($"  {PropertyPath.FullPath((Customer c) => c.Address.City)}");

Console.WriteLine();
Console.WriteLine("== Exercise 5: closure gotcha ==");
Console.WriteLine($"  buggy: {ClosureGotcha.Buggy()}, fixed: {ClosureGotcha.Fixed()}");

internal sealed record Address(string City);
internal sealed record Customer(string Name, Address Address);
