# Lesson 05: Modern C#: Nullability, Pattern Matching, and C# 12 to 14

**Goal:** Write C# the way modern teams write it: null-safe, expression-oriented, and concise. This lesson covers the features that most separate "C# 2015" code from "C# 2026" code.

**Prerequisites:** Lesson 04
**Time:** about 4 hours

---

## 1. Nullable reference types (NRT)

With `<Nullable>enable</Nullable>` (on by default in new projects), the compiler tracks whether reference-type variables might be `null`:

```csharp
string name = "Ada";       // non-nullable: compiler warns if you assign null
string? nickname = null;   // nullable: allowed to be null

Console.WriteLine(name.Length);       // fine
Console.WriteLine(nickname.Length);   // warning CS8602: possible null dereference

if (nickname is not null)
    Console.WriteLine(nickname.Length);   // fine: compiler knows it's not null here
```

This is **static analysis only**. At runtime, `string` and `string?` are the same type. Warnings, not errors, unless you make them errors. In enterprise projects, do:

```xml
<PropertyGroup>
  <Nullable>enable</Nullable>
  <WarningsAsErrors>Nullable</WarningsAsErrors>
</PropertyGroup>
```

### Null operators

```csharp
string? input = GetInput();

int? len = input?.Length;                   // null-conditional: null if input is null
int safeLen = input?.Length ?? 0;           // null-coalescing: default value
input ??= "default";                        // assign only if null
string definitely = input!;                 // null-forgiving: "trust me" (avoid; it hides bugs)

// C# 14: null-conditional assignment
Customer? customer = FindCustomer();
customer?.LastSeenUtc = DateTime.UtcNow;    // only assigns if customer is not null
```

### Guard clauses

```csharp
public void Register(string email, Customer customer)
{
    ArgumentException.ThrowIfNullOrWhiteSpace(email);
    ArgumentNullException.ThrowIfNull(customer);
    // compiler now knows both are non-null
}
```

### Nullable attributes

Help the compiler understand your APIs:

```csharp
public bool TryFind(int id, [NotNullWhen(true)] out Customer? customer) { ... }

if (repo.TryFind(5, out var c))
    Console.WriteLine(c.Name);   // no warning: c is non-null when true is returned
```

Other useful ones in `System.Diagnostics.CodeAnalysis`: `[MaybeNull]`, `[NotNull]`, `[MemberNotNull]`, `[DoesNotReturn]`.

**Value types** have their own nullability: `int?` is `Nullable<int>`, with `.HasValue` and `.Value`. The `?.` and `??` operators work the same way.

---

## 2. Pattern matching

Pattern matching lets you test a value's shape and extract data in one step. It's one of C#'s most powerful features.

### `is` patterns

```csharp
object o = 42;

if (o is int n && n > 10) Console.WriteLine($"big int {n}");    // type pattern + declaration
if (o is not null) { }                                          // negation
if (o is int or long) { }                                       // or
if (o is >= 0 and < 100) { }                                    // relational + and
```

### Switch expressions

```csharp
public abstract record Shape;
public record Circle(double Radius) : Shape;
public record Rectangle(double Width, double Height) : Shape;
public record Triangle(double Base, double Height) : Shape;

static double Area(Shape shape) => shape switch
{
    Circle { Radius: var r } => Math.PI * r * r,          // property pattern
    Rectangle(var w, var h) when w == h => w * w,         // positional pattern + guard
    Rectangle(var w, var h) => w * h,
    Triangle t => 0.5 * t.Base * t.Height,                // type pattern
    null => throw new ArgumentNullException(nameof(shape)),
    _ => throw new NotSupportedException($"Unknown shape {shape.GetType().Name}")
};
```

The compiler warns if your switch isn't exhaustive.

### Property, relational, and tuple patterns

```csharp
static decimal ShippingCost(Order order) => order switch
{
    { Total: >= 100 } => 0m,
    { Customer.IsPremium: true } => 0m,                      // extended property pattern
    { ShippingAddress.Country: "US", Weight: < 1 } => 4.99m,
    { ShippingAddress.Country: "US" } => 9.99m,
    _ => 24.99m
};

static string Classify(int temp, bool raining) => (temp, raining) switch
{
    (< 0, _) => "Freezing",
    (< 15, true) => "Cold and wet",
    (< 15, false) => "Cold",
    (>= 25, false) => "Hot and dry",
    _ => "Mild"
};
```

### List patterns (C# 11)

```csharp
static string Describe(int[] values) => values switch
{
    [] => "empty",
    [var only] => $"one item: {only}",
    [var first, .., var last] => $"from {first} to {last}",
};

static bool IsCommand(string[] args) => args is ["run", _, ..];
```

---

## 3. Primary constructors and collection expressions (C# 12)

You saw these already. Recap of the idioms:

```csharp
// Primary constructor: concise DI and simple types
public sealed class PriceCalculator(ITaxService tax, ILogger<PriceCalculator> logger)
{
    public decimal Calculate(decimal net) => net + tax.TaxFor(net);
}

// Collection expressions work with arrays, lists, spans, sets, immutable collections...
int[] arr = [1, 2, 3];
List<string> list = [];
HashSet<int> set = [1, 2, 2, 3];
ReadOnlySpan<char> vowels = ['a', 'e', 'i', 'o', 'u'];
IEnumerable<int> combined = [..arr, 4, ..set];
```

Other C# 12 features: **alias any type** (`using Point = (int X, int Y);`), **default lambda parameters** (`var inc = (int x, int by = 1) => x + by;`).

---

## 4. C# 13 highlights

- **`params` collections**: `params ReadOnlySpan<T>`, `params IEnumerable<T>`, etc. Faster than `params T[]`.
- **New `System.Threading.Lock` type**: `private readonly Lock _gate = new(); lock (_gate) { ... }` is faster and clearer than locking on an `object`.
- **`\e` escape** for the ESC character (terminal colors).
- **Partial properties** (useful with source generators).
- **`ref struct` can implement interfaces**, and generics can use `allows ref struct`.

---

## 5. C# 14 highlights (with .NET 10)

### Extension members

Classic **extension methods** let you "add" methods to existing types:

```csharp
public static class StringExtensions
{
    public static string Truncate(this string value, int max) =>
        value.Length <= max ? value : value[..max] + "…";
}

"Hello, world".Truncate(5);   // "Hello…"
```

C# 14 adds **extension blocks**, which also allow extension **properties** and **static** extension members:

```csharp
public static class EnumerableExtensions
{
    extension<T>(IEnumerable<T> source)
    {
        // Extension property
        public bool IsEmpty => !source.Any();

        // Extension method (same as before, new syntax)
        public IEnumerable<T> WhereNotNull() => source.Where(x => x is not null);
    }

    extension(DateOnly)
    {
        // Static extension member: called as DateOnly.Today
        public static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
    }
}

List<int> nums = [];
if (nums.IsEmpty) Console.WriteLine("nothing here");
var today = DateOnly.Today;
```

Guidelines for extensions: use them for helpers on types you don't own or for fluent APIs. Don't use them to hide core business logic; it makes code hard to discover.

### The `field` keyword

Covered in Lesson 03. It removes most hand-written backing fields.

### Other C# 14 features

- **Null-conditional assignment**: `a?.B = c;` (section 1).
- **`nameof` with unbound generics**: `nameof(List<>)` gives `"List"`.
- **Lambda parameter modifiers without types**: given `delegate bool TryParse<T>(string text, out T result);`, you can now write `TryParse<int> parse = (text, out result) => int.TryParse(text, out result);` without spelling out the parameter types.
- **Implicit span conversions**: arrays convert to `Span<T>`/`ReadOnlySpan<T>` automatically in more places, so span-based APIs "just work."
- **Partial constructors and events** (mainly for source generators).
- **User-defined compound assignment operators** (`+=` can be overloaded directly for performance).

---

## 6. Other modern idioms you'll see everywhere

```csharp
// Target-typed new
Dictionary<string, List<int>> map = new();

// Tuple swap
(a, b) = (b, a);

// Expression-bodied members everywhere
public override string ToString() => $"{Name}";

// Discards: ignore values you don't need
_ = int.TryParse("5", out _);

// Static lambdas: guarantee no captured state (prevents accidental allocations)
Func<int, int> square = static x => x * x;

// Using declarations (Lesson 07)
using var stream = File.OpenRead("data.bin");

// Required members
public class Settings { public required string ConnectionString { get; init; } }

// String interpolation with format and alignment
Console.WriteLine($"{"Name",-10}|{"Total",10:C}");

// Generic attributes (C# 11)
[TypeConverter<MyConverter>] public class Widget { }
```

---

## 7. Putting it together: before and after

**2012-style C#:**

```csharp
public class Discounter
{
    private readonly ICustomerRepository _repo;
    public Discounter(ICustomerRepository repo) { _repo = repo; }

    public decimal GetDiscount(int customerId)
    {
        var customer = _repo.Find(customerId);
        if (customer == null) return 0;
        if (customer.Orders == null || customer.Orders.Count == 0) return 0;
        if (customer.Tier == "Gold") return 0.15m;
        if (customer.Tier == "Silver" && customer.Orders.Count > 10) return 0.10m;
        return 0.05m;
    }
}
```

**Modern C#:**

```csharp
public sealed class Discounter(ICustomerRepository repo)
{
    public decimal GetDiscount(int customerId) => repo.Find(customerId) switch
    {
        null or { Orders: [] } => 0m,
        { Tier: CustomerTier.Gold } => 0.15m,
        { Tier: CustomerTier.Silver, Orders.Count: > 10 } => 0.10m,
        _ => 0.05m
    };
}
```

Note the `Tier` also became an enum instead of a magic string, and `Orders` is a non-nullable collection.

> **Coming from Kotlin/Swift:** NRT ≈ Kotlin's `String?`, but enforced by warnings and erased at runtime. Switch expressions ≈ Kotlin `when` / Swift `switch`. Extension blocks ≈ Kotlin extension properties.
>
> **Coming from TypeScript:** NRT ≈ `strictNullChecks`. Pattern matching ≈ discriminated union narrowing, using records as the "cases."
>
> **Coming from Rust/F#:** C# doesn't have built-in discriminated unions yet (a proposal is in progress). Abstract records + switch expressions are the current idiom.

---

## Exercises

> **Worked solutions:** [solutions/05-modern-csharp](solutions/05-modern-csharp/README.md). Try each exercise yourself before you look.

1. **Null-proof:** Take an existing piece of your code from earlier lessons (or the Library exercise) and turn on `WarningsAsErrors` for nullable. Fix every warning without using `!`.
2. **Expression evaluator:** Model arithmetic expressions as records: `Num(double)`, `Add(Expr, Expr)`, `Mul(Expr, Expr)`, `Neg(Expr)`, `Var(string)`. Write `Evaluate(Expr, IReadOnlyDictionary<string,double>)` and `Simplify(Expr)` (e.g., `Mul(x, Num(1))` → `x`, `Add(Num(0), x)` → `x`) using switch expressions only.
3. **Command parser:** Use list patterns to parse `string[] args` for a CLI: `["add", var name, var qty]`, `["remove", var name]`, `["list"]`, `["list", "--sort", var field]`, anything else → usage message.
4. **Extension members:** Write an extension block for `IEnumerable<decimal>` that adds a `Median` property and a `StandardDeviation()` method.
5. **Refactor:** Find the oldest C# code you can on GitHub (search for a 2010-era repo) and rewrite one class in modern style. Compare line counts.

## Check yourself

1. Are nullable reference types checked at runtime? What does that mean for public library APIs?
2. What's the difference between `?.`, `??`, `??=`, and `!`?
3. Write a switch expression that returns "teen" for ages 13-19 using a relational pattern.
4. What does the list pattern `[_, .., > 10]` match?
5. What can C# 14 extension blocks do that classic extension methods couldn't?

## Further reading

- What's new in C# 14: https://learn.microsoft.com/dotnet/csharp/whats-new/csharp-14
- Nullable reference types: https://learn.microsoft.com/dotnet/csharp/nullable-references
- Pattern matching: https://learn.microsoft.com/dotnet/csharp/fundamentals/functional/pattern-matching
- Extension members: https://learn.microsoft.com/dotnet/csharp/programming-guide/classes-and-structs/extension-methods
