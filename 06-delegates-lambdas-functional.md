# Lesson 06: Delegates, Events, Lambdas, and Functional Style

**Goal:** Treat functions as values, understand events and closures, and apply functional techniques (immutability, pure functions, the Result pattern) that make enterprise code easier to test and reason about.

**Prerequisites:** Lesson 05
**Time:** about 3 hours

---

## 1. Delegates: type-safe function references

A **delegate** is a type that represents a method signature. A delegate instance points to one or more methods.

```csharp
// Declaring a custom delegate type (rarely needed today)
public delegate decimal PriceRule(decimal price);

PriceRule tenPercentOff = p => p * 0.9m;
decimal result = tenPercentOff(100m);   // 90
```

In practice, use the built-in generic delegates:

| Delegate | Signature | Example |
|---|---|---|
| `Action` | `void ()` | `Action log = () => Console.WriteLine("hi");` |
| `Action<T1,...>` | `void (T1, ...)` | `Action<string> print = Console.WriteLine;` |
| `Func<TResult>` | `TResult ()` | `Func<DateTime> now = () => DateTime.UtcNow;` |
| `Func<T1,...,TResult>` | `TResult (T1, ...)` | `Func<int, int, int> add = (a, b) => a + b;` |
| `Predicate<T>` | `bool (T)` | `Predicate<int> isEven = n => n % 2 == 0;` |

```csharp
// Method group conversion: pass a method name directly
static bool IsPositive(int n) => n > 0;
var positives = new[] { -1, 2, 3 }.Where(IsPositive);

// Higher-order function: takes and returns functions
static Func<T, T> Twice<T>(Func<T, T> f) => x => f(f(x));
var addFour = Twice<int>(x => x + 2);
Console.WriteLine(addFour(10));   // 14

// Natural type inference for lambdas (C# 10)
var parse = (string s) => int.Parse(s);   // inferred as Func<string, int>
```

---

## 2. Lambdas and closures

A lambda can **capture** variables from its surrounding scope. The captured variable is shared, not copied:

```csharp
int counter = 0;
Action increment = () => counter++;
increment();
increment();
Console.WriteLine(counter);   // 2
```

Closures allocate a hidden object to hold captured variables. In hot paths, use `static` lambdas to guarantee nothing is captured:

```csharp
var squares = numbers.Select(static n => n * n);
```

### A classic closure gotcha

```csharp
var actions = new List<Action>();
for (int i = 0; i < 3; i++)
{
    actions.Add(() => Console.Write(i));
}
foreach (var a in actions) a();   // prints 333: all lambdas captured the same i
```

Fix by copying into a loop-local variable: `int copy = i; actions.Add(() => Console.Write(copy));`. (`foreach` loop variables are fresh each iteration, so `foreach` doesn't have this bug.)

---

## 3. Events

Events are the .NET implementation of the observer pattern. They're built on delegates, but only the declaring class can raise them; outsiders can only subscribe (`+=`) and unsubscribe (`-=`).

```csharp
public sealed class StockTicker
{
    public event EventHandler<PriceChangedEventArgs>? PriceChanged;

    private decimal _price;
    public string Symbol { get; }

    public StockTicker(string symbol) => Symbol = symbol;

    public void Update(decimal newPrice)
    {
        if (newPrice == _price) return;
        var old = _price;
        _price = newPrice;
        PriceChanged?.Invoke(this, new PriceChangedEventArgs(old, newPrice));   // null-safe raise
    }
}

public sealed class PriceChangedEventArgs(decimal oldPrice, decimal newPrice) : EventArgs
{
    public decimal OldPrice { get; } = oldPrice;
    public decimal NewPrice { get; } = newPrice;
}

// Subscribe
var ticker = new StockTicker("MSFT");
ticker.PriceChanged += (sender, e) => Console.WriteLine($"{e.OldPrice} -> {e.NewPrice}");
ticker.Update(410.5m);
```

**Memory leak warning:** a subscription keeps the subscriber alive as long as the publisher lives. If a short-lived object subscribes to a long-lived publisher, unsubscribe (`-=`) when done (usually in `Dispose`).

**Enterprise reality:** events are common in UI code (WinForms, WPF, MAUI, Blazor). In backend services, you'll more often use dependency-injected handlers, `IObservable<T>`, channels (Lesson 08), or message brokers (Lesson 20) for decoupling.

---

## 4. Expression trees

A lambda assigned to `Expression<Func<...>>` is compiled into a **data structure describing the code** instead of executable code. This is how EF Core turns LINQ into SQL.

```csharp
Func<int, bool> compiled = x => x > 5;                 // executable delegate
Expression<Func<int, bool>> tree = x => x > 5;         // data: a BinaryExpression

Console.WriteLine(tree.Body);                          // (x > 5)
Console.WriteLine(tree.Body.NodeType);                 // GreaterThan
var fn = tree.Compile();                               // can still compile and run it
```

You rarely build expression trees by hand, but understanding them explains why some C# code can't be translated to SQL (Lesson 15).

---

## 5. Functional techniques for enterprise code

C# is multi-paradigm. These functional habits pay off enormously in large codebases.

### Prefer immutability

```csharp
public sealed record Address(string Street, string City, string PostalCode);

public sealed record Customer(Guid Id, string Name, Address Address)
{
    public Customer Relocate(Address newAddress) => this with { Address = newAddress };
}
```

Immutable objects are thread-safe, easy to cache, and can't be put into an invalid state after construction.

### Prefer pure functions for business rules

A pure function's output depends only on its inputs and it has no side effects. Pure functions are trivial to unit test.

```csharp
// Impure: hidden dependency on the clock
public static bool IsExpired(Subscription s) => s.EndsOn < DateTime.UtcNow;

// Pure: the caller supplies the time
public static bool IsExpired(Subscription s, DateTimeOffset now) => s.EndsOn < now;
```

.NET provides `TimeProvider` for this purpose; inject `TimeProvider` instead of calling `DateTime.UtcNow` directly, and use `FakeTimeProvider` in tests (Lesson 11).

### The Result pattern: errors as values

Exceptions are for *exceptional* situations. For expected failures (validation, "not found," business-rule violations), many teams return a result object instead:

```csharp
public readonly record struct Error(string Code, string Message);

public readonly struct Result<T>
{
    private readonly T? _value;
    public Error? Error { get; }
    public bool IsSuccess => Error is null;
    public T Value => IsSuccess ? _value! : throw new InvalidOperationException("No value on failure");

    private Result(T? value, Error? error) => (_value, Error) = (value, error);

    public static Result<T> Success(T value) => new(value, null);
    public static Result<T> Failure(Error error) => new(default, error);

    public static implicit operator Result<T>(T value) => Success(value);
    public static implicit operator Result<T>(Error error) => Failure(error);

    public TOut Match<TOut>(Func<T, TOut> onSuccess, Func<Error, TOut> onFailure) =>
        IsSuccess ? onSuccess(_value!) : onFailure(Error!.Value);

    public Result<TOut> Map<TOut>(Func<T, TOut> map) =>
        IsSuccess ? map(_value!) : Error!.Value;

    public Result<TOut> Bind<TOut>(Func<T, Result<TOut>> next) =>
        IsSuccess ? next(_value!) : Error!.Value;
}
```

Usage:

```csharp
static Result<decimal> ParseAmount(string text) =>
    decimal.TryParse(text, out var v) ? v : new Error("amount.invalid", $"'{text}' is not a number");

static Result<decimal> EnsurePositive(decimal v) =>
    v > 0 ? v : new Error("amount.negative", "Amount must be positive");

string message = ParseAmount("42.50")
    .Bind(EnsurePositive)
    .Map(v => v * 1.2m)
    .Match(
        ok => $"Total with tax: {ok:C}",
        err => $"Error {err.Code}: {err.Message}");
```

In Lesson 14 you'll map `Result` failures to HTTP `ProblemDetails` responses. Libraries like **ErrorOr**, **FluentResults**, and **OneOf** offer polished versions. Pick one convention per codebase and stick to it.

### Composition over configuration

Small functions composed together are easier to change than large classes with many flags:

```csharp
Func<decimal, decimal> applyDiscount = p => p * 0.9m;
Func<decimal, decimal> addTax = p => p * 1.2m;
Func<decimal, decimal> round = p => Math.Round(p, 2);

static Func<T, T> Pipe<T>(params Func<T, T>[] steps) =>
    input => steps.Aggregate(input, (acc, step) => step(acc));

var pricing = Pipe(applyDiscount, addTax, round);
Console.WriteLine(pricing(19.99m));
```

> **Coming from JavaScript:** delegates ≈ function types, but statically typed. Events ≈ `EventEmitter`. Closures behave the same way.
>
> **Coming from Java:** `Func`/`Action` ≈ `Function`/`Consumer`/`Supplier`, but generic over any arity and no boxing. C# lambdas can modify captured locals (Java requires effectively final).
>
> **Coming from F#/Haskell:** `Map`/`Bind` above are `Select`/`SelectMany`. You can even implement `Select`/`SelectMany` on `Result<T>` to use LINQ query syntax as do-notation.

---

## Exercises

> **Worked solutions:** [solutions/06-functional](solutions/06-functional/README.md). Try each exercise yourself before you look.

1. **Validation pipeline:** Write a `Validator<T>` that holds a list of `Func<T, Error?>` rules, with a fluent `Rule(...)` method, and a `Validate(T)` method that returns all errors. Use it to validate a `CustomerRegistration` record.
2. **Event aggregator:** Build a simple in-process `EventBus` with `Subscribe<TEvent>(Action<TEvent>)` returning an `IDisposable` that unsubscribes, and `Publish<TEvent>(TEvent)`. Test that disposing the subscription stops delivery.
3. **Result everywhere:** Rewrite the `Library.Borrow` method from Lesson 03 to return `Result<Loan>` instead of throwing for business-rule violations. Chain two operations with `Bind`.
4. **Expression trees:** Write a method `string PropertyName<T, TProp>(Expression<Func<T, TProp>> selector)` that returns `"City"` for `c => c.Address.City`... then make it return `"Address.City"`.
5. **Closure gotcha:** Reproduce the `for`-loop capture bug, fix it, and use the Visual Studio debugger to inspect the compiler-generated closure class (`<>c__DisplayClass`).

## Check yourself

1. What's the difference between `Func<int, bool>` and `Expression<Func<int, bool>>`?
2. Why can event subscriptions cause memory leaks?
3. When should you throw an exception versus return a failure result?
4. What is a pure function, and why is `DateTime.UtcNow` inside business logic a problem?
5. What does `static` on a lambda guarantee?

## Further reading

- Delegates and events: https://learn.microsoft.com/dotnet/csharp/delegates-overview
- Lambda expressions: https://learn.microsoft.com/dotnet/csharp/language-reference/operators/lambda-expressions
- Functional programming in C#: https://learn.microsoft.com/dotnet/standard/linq/concepts-terminology-functional-transformation
- `TimeProvider`: https://learn.microsoft.com/dotnet/standard/datetime/timeprovider-overview
