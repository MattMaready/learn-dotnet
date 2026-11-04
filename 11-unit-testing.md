# Lesson 11: Unit Testing

**Goal:** Write fast, readable, trustworthy unit tests with xUnit, use test doubles appropriately, and design code that is easy to test. From here on, every lesson's exercises should include tests.

**Prerequisites:** Lesson 10
**Time:** about 3.5 hours

---

## 1. The .NET testing landscape

| Tool | Purpose | Notes |
|---|---|---|
| **xUnit v3** | Test framework | Most popular for new .NET projects; used by the .NET team. |
| MSTest, NUnit | Test frameworks | Also fully supported; fine choices if your team already uses them. |
| **Shouldly** or built-in `Assert` | Assertions | Readable assertion messages. (FluentAssertions v8+ requires a commercial license.) |
| **NSubstitute** or Moq | Test doubles (mocks/stubs) | NSubstitute has the cleanest syntax. |
| **Bogus** / AutoFixture | Test data generation | |
| `Microsoft.Extensions.TimeProvider.Testing` | `FakeTimeProvider` | Control time in tests |
| coverlet / Microsoft Code Coverage | Coverage | |
| **Microsoft.Testing.Platform** | Modern test runner | Replaces VSTest; supported by xUnit v3, MSTest, NUnit |

Test projects are normal projects that reference the code under test. Run them with `dotnet test` or **Test Explorer** in Visual Studio (`Ctrl+E, T`).

> **.NET 10 + xUnit v3:** add this to the `global.json` at your solution root, or `dotnet test` fails with *"Testing with VSTest target is no longer supported"* (Lesson 10 explains `global.json`):
>
> ```json
> { "test": { "runner": "Microsoft.Testing.Platform" } }
> ```
>
> With it on, run one project with `dotnet test --project MyApp.Tests`, or everything with `dotnet test --solution MyApp.slnx`.

---

## 2. Your first tests

Code under test (`Contoso.Orders.Domain`):

```csharp
namespace Contoso.Orders.Domain;

public sealed class ShoppingCart
{
    private readonly Dictionary<string, CartLine> _lines = [];

    public IReadOnlyCollection<CartLine> Lines => _lines.Values;
    public decimal Subtotal => _lines.Values.Sum(l => l.Total);

    public void Add(string sku, decimal unitPrice, int quantity = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sku);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        _lines[sku] = _lines.TryGetValue(sku, out var existing)
            ? existing with { Quantity = existing.Quantity + quantity }
            : new CartLine(sku, unitPrice, quantity);
    }
}

public sealed record CartLine(string Sku, decimal UnitPrice, int Quantity)
{
    public decimal Total => UnitPrice * Quantity;
}
```

Tests (`Contoso.Orders.Domain.Tests`):

```csharp
using Contoso.Orders.Domain;
using Shouldly;

namespace Contoso.Orders.Domain.Tests;

public class ShoppingCartTests
{
    [Fact]
    public void Add_NewSku_AddsLine()
    {
        // Arrange
        var cart = new ShoppingCart();

        // Act
        cart.Add("SKU-1", 10m, 2);

        // Assert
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
    public void Add_NonPositiveQuantity_Throws(int quantity)
    {
        var cart = new ShoppingCart();

        Should.Throw<ArgumentOutOfRangeException>(() => cart.Add("SKU-1", 10m, quantity));
    }
}
```

Key ideas:
- **`[Fact]`**: a test with no parameters. **`[Theory]`**: a parameterized test; data via `[InlineData]`, `[MemberData]`, or `[ClassData]`.
- **Arrange / Act / Assert**: keep the three phases visually distinct.
- **Naming**: `Method_Scenario_ExpectedResult` (or a sentence style; pick one per team).
- xUnit creates a **new instance of the test class for each test**, so fields are fresh every time. Use the constructor for setup and `IDisposable`/`IAsyncLifetime` for teardown.

### Running tests in Visual Studio

- **Test Explorer**: run, debug, filter, group by class/trait.
- Right-click inside a test > **Run Tests** / **Debug Tests**.
- **Live Unit Testing** (Enterprise edition) runs affected tests as you type.
- CLI: `dotnet test --project Contoso.Orders.Domain.Tests --filter "FullyQualifiedName~ShoppingCart"` (xUnit v3 also has simpler filters, e.g. `--filter-class "*ShoppingCartTests"`).

---

## 3. Testing async code and time

```csharp
public sealed class SubscriptionService(ISubscriptionRepository repo, TimeProvider time)
{
    public async Task<bool> IsActiveAsync(Guid userId, CancellationToken ct = default)
    {
        var sub = await repo.FindAsync(userId, ct);
        return sub is not null && sub.EndsAt > time.GetUtcNow();
    }
}
```

```csharp
public class SubscriptionServiceTests
{
    private readonly ISubscriptionRepository _repo = Substitute.For<ISubscriptionRepository>();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly SubscriptionService _sut;

    public SubscriptionServiceTests() => _sut = new SubscriptionService(_repo, _time);

    [Fact]
    public async Task IsActive_WhenNotExpired_ReturnsTrue()
    {
        var userId = Guid.NewGuid();
        _repo.FindAsync(userId, Arg.Any<CancellationToken>())
             .Returns(new Subscription(userId, EndsAt: _time.GetUtcNow().AddDays(1)));

        var result = await _sut.IsActiveAsync(userId, TestContext.Current.CancellationToken);

        result.ShouldBeTrue();
    }

    [Fact]
    public async Task IsActive_AfterExpiry_ReturnsFalse()
    {
        var userId = Guid.NewGuid();
        _repo.FindAsync(userId, Arg.Any<CancellationToken>())
             .Returns(new Subscription(userId, EndsAt: _time.GetUtcNow().AddDays(1)));

        _time.Advance(TimeSpan.FromDays(2));   // time travel

        (await _sut.IsActiveAsync(userId)).ShouldBeFalse();
    }
}
```

Async tests return `Task`. xUnit v3 provides `TestContext.Current.CancellationToken`, which is cancelled if the test run is aborted or times out.

---

## 4. Test doubles with NSubstitute

| Kind | What it does | NSubstitute |
|---|---|---|
| **Stub** | Returns canned answers | `repo.Find(1).Returns(customer);` |
| **Mock** | You verify it was called | `await emailSender.Received(1).SendAsync(Arg.Is<Email>(e => e.To == "a@b.com"), Arg.Any<CancellationToken>());` |
| **Fake** | Working lightweight implementation | Hand-written `InMemoryOrderRepository` |
| **Spy** | Records calls for later inspection | `ReceivedCalls()` |

```csharp
var gateway = Substitute.For<IPaymentGateway>();
gateway.ChargeAsync(Arg.Any<decimal>(), Arg.Any<CancellationToken>())
       .Returns(PaymentResult.Declined("insufficient funds"));

gateway.When(g => g.RefundAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()))
       .Do(_ => throw new TimeoutException());

await gateway.DidNotReceive().RefundAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
```

### When to use mocks (and when not to)

- **Mock things at the edges you don't own**: payment gateways, email, message buses, the clock.
- **Don't mock what you own just to isolate every class.** Over-mocked tests break on every refactor and verify implementation details rather than behavior. Prefer real domain objects and **fakes** (an in-memory repository) where practical.
- **Don't mock `DbContext`**. Use a real database in integration tests (Lesson 23).
- **Test behavior, not implementation.** Assert on outcomes (return values, state changes, messages sent), not on which private helpers were called.

---

## 5. Designing for testability

The things that make code hard to test are almost always the same:

| Problem | Fix |
|---|---|
| `new`-ing dependencies inside a class | Inject interfaces through the constructor (Lesson 12) |
| `DateTime.Now`, `Guid.NewGuid()`, `Random` inline | Inject `TimeProvider`, an ID generator, or pass values in |
| Static mutable state / singletons | Instance services registered in DI |
| Huge methods doing I/O and logic together | Separate pure decision logic from I/O ("functional core, imperative shell") |
| Hidden file/network access | Abstractions like `IFileSystem` (System.IO.Abstractions) or `HttpMessageHandler` |

**Functional core, imperative shell** example:

```csharp
// Pure, trivially testable with no doubles
public static class LateFeePolicy
{
    public static decimal Calculate(DateOnly due, DateOnly returned, decimal dailyRate) =>
        returned <= due ? 0m : Math.Min((returned.DayNumber - due.DayNumber) * dailyRate, 20m);
}

// Thin shell that does I/O and calls the core
public sealed class ReturnBookHandler(ILoanRepository loans, TimeProvider time)
{
    public async Task HandleAsync(Guid loanId, CancellationToken ct)
    {
        var loan = await loans.GetAsync(loanId, ct);
        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        loan.Close(today, LateFeePolicy.Calculate(loan.DueOn, today, 0.25m));
        await loans.SaveAsync(loan, ct);
    }
}
```

---

## 6. Test data and fixtures

```csharp
// Test data builders keep tests focused on what matters
public sealed class OrderBuilder
{
    private string _customer = "cust-1";
    private readonly List<OrderLine> _lines = [new("SKU-1", 1, 10m)];

    public OrderBuilder ForCustomer(string id) { _customer = id; return this; }
    public OrderBuilder WithLine(string sku, int qty, decimal price) { _lines.Add(new(sku, qty, price)); return this; }
    public Order Build() => Order.Create(_customer, _lines);
}

var order = new OrderBuilder().WithLine("SKU-2", 3, 5m).Build();
```

- **Class fixtures** (`IClassFixture<T>`) share expensive setup across tests in one class.
- **Collection fixtures** share across classes (e.g., one database container for many test classes).
- **Bogus** generates realistic fake data: `new Faker<Customer>().RuleFor(c => c.Email, f => f.Internet.Email())`.

---

## 7. Coverage and quality

```powershell
# once per test project:
dotnet add package Microsoft.Testing.Extensions.CodeCoverage

dotnet test --project Contoso.Orders.Domain.Tests --coverage --coverage-output-format cobertura --results-directory TestResults
dotnet tool install -g dotnet-reportgenerator-globaltool
reportgenerator -reports:TestResults/**/*.cobertura.xml -targetdir:coverage-report
```

Coverage tells you what is **not** tested, not whether your tests are good. Aim for high coverage of domain and application logic; don't chase 100%. **Mutation testing** with **Stryker.NET** (`dotnet stryker`) checks whether your tests actually catch bugs.

### The test pyramid for a .NET service

```
            /\        A few end-to-end tests (Playwright)
           /  \
          /----\      Integration tests: real HTTP + real DB in containers (Lesson 23)
         /      \
        /--------\    Many fast unit tests: domain logic, handlers, validators
```

> **Coming from Java:** xUnit ≈ JUnit 5, `[Theory]` ≈ `@ParameterizedTest`, NSubstitute/Moq ≈ Mockito.
>
> **Coming from JS:** xUnit ≈ Jest/Vitest (but tests are classes with attributes), NSubstitute ≈ `jest.fn()`. There's no module mocking; you design for injection instead.
>
> **Coming from Python:** xUnit ≈ pytest, `[Theory]` ≈ `@pytest.mark.parametrize`, class fixtures ≈ module-scoped fixtures.

---

## Exercises

> **Worked solutions:** [solutions/11-testing](solutions/11-testing/README.md). Try each exercise yourself before you look.

1. **Test the cart:** Add `Remove(string sku)`, `ApplyCoupon(Coupon coupon)` (percentage or fixed amount, never below zero), and tests for each rule, including edge cases. Use `[Theory]` with `[MemberData]` for coupon cases.
2. **Testable clock:** Refactor a class that uses `DateTime.UtcNow` to use `TimeProvider`, then test a "business hours only" rule with `FakeTimeProvider` for Friday 4:59 PM, 5:00 PM, and Saturday.
3. **Mock the edge:** Write an `OrderPlacementService` that charges a payment gateway and sends a confirmation email. Test: payment declined → no email; payment ok → email sent once with the right order ID; email failure → order still placed (and a warning is logged).
4. **Fakes vs mocks:** Write the same test twice: once with an NSubstitute `IOrderRepository`, once with an `InMemoryOrderRepository` fake. Then rename a repository method and see which test breaks more.
5. **Mutation testing:** Run Stryker.NET on your domain project. Kill at least three surviving mutants by improving tests.

## Check yourself

1. What's the difference between `[Fact]` and `[Theory]`?
2. Why does xUnit create a new class instance per test, and how does that affect setup?
3. What is the difference between a stub, a mock, and a fake?
4. Name three things that make code hard to unit test and how to fix each.
5. What does code coverage *not* tell you?

## Further reading

- Unit testing best practices: https://learn.microsoft.com/dotnet/core/testing/unit-testing-best-practices
- xUnit v3: https://xunit.net/
- NSubstitute: https://nsubstitute.github.io/
- Testing with `FakeTimeProvider`: https://learn.microsoft.com/dotnet/api/microsoft.extensions.time.testing.faketimeprovider
