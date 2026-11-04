# Lesson 03: Classes, Structs, Records, and Interfaces

**Goal:** Model a domain with C#'s type system: classes, properties, constructors, records, structs, enums, interfaces, and inheritance. Learn when to choose each.

**Prerequisites:** Lesson 02
**Time:** about 4 hours

---

## 1. Classes and properties

C# has **properties**: members that look like fields from the outside but run code (getters/setters). In idiomatic C#, public data is always exposed through properties, never public fields.

```csharp
namespace Shop.Domain;

public class Product
{
    // Private field (backing storage)
    private decimal _price;

    // Auto-property: compiler generates the backing field
    public required string Name { get; init; }        // required + init: must be set at creation, then immutable
    public string? Description { get; set; }          // nullable: may be null
    public Guid Id { get; } = Guid.NewGuid();         // get-only, initialized once
    public DateTime CreatedUtc { get; private set; } = DateTime.UtcNow;

    // Full property with validation
    public decimal Price
    {
        get => _price;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _price = value;
        }
    }

    // Computed (read-only) property
    public bool IsFree => Price == 0;

    // Method
    public void ApplyDiscount(decimal percent) => Price -= Price * percent / 100m;

    public override string ToString() => $"{Name} ({Price:C})";
}
```

Creating objects:

```csharp
var p = new Product { Name = "Keyboard", Price = 49.99m };   // object initializer
Product q = new() { Name = "Mouse" };                        // target-typed new
// p.Name = "x";   // compile error: init-only
```

### The `field` keyword (C# 14)

You often need a little validation but don't want to declare a backing field by hand. C# 14 lets you use `field` inside an accessor to refer to the compiler-generated backing field:

```csharp
public class Customer
{
    public string Email
    {
        get;
        set => field = value?.Trim().ToLowerInvariant()
                       ?? throw new ArgumentNullException(nameof(value));
    } = "";
}
```

### Access modifiers

| Modifier | Visible to |
|---|---|
| `public` | everyone |
| `private` | the containing type only (default for members) |
| `protected` | the type and derived types |
| `internal` | the same assembly (project) (default for top-level types) |
| `protected internal` | same assembly OR derived types |
| `private protected` | derived types in the same assembly |
| `file` | the same source file only (C# 11) |

**Enterprise tip:** Make types `internal` unless another project needs them. Smaller public surface = easier refactoring.

---

## 2. Constructors

```csharp
public class BankAccount
{
    private readonly List<decimal> _transactions = [];   // readonly: reference can't be reassigned

    public string Owner { get; }
    public decimal Balance => _transactions.Sum();

    public BankAccount(string owner, decimal initialDeposit)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        Owner = owner;
        Deposit(initialDeposit);
    }

    // Constructor chaining
    public BankAccount(string owner) : this(owner, 0m) { }

    public void Deposit(decimal amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        _transactions.Add(amount);
    }
}
```

### Primary constructors (C# 12)

Parameters declared on the type itself are in scope for the whole class body. This is the idiomatic way to do dependency injection in modern C# (Lesson 12):

```csharp
public class OrderService(IOrderRepository repository, ILogger<OrderService> logger)
{
    public async Task PlaceAsync(Order order)
    {
        logger.LogInformation("Placing order {OrderId}", order.Id);
        await repository.AddAsync(order);
    }
}
```

Primary constructor parameters are **not** properties and they are mutable captured variables. If you need a public property, assign it: `public string Name { get; } = name;`.

### Static members and static classes

```csharp
public static class Slug
{
    public static string From(string text) =>
        string.Join('-', text.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
}

public class Counter
{
    private static int s_instances;          // shared across all instances
    public Counter() => s_instances++;
    public static int Instances => s_instances;
}
```

---

## 3. Records: types for data

A **record** is a class (or struct) with compiler-generated **value equality**, a readable `ToString()`, deconstruction, and non-destructive mutation with `with`. Use records for DTOs, messages, value objects, and anything immutable.

```csharp
public record Money(decimal Amount, string Currency);         // positional record (reference type)

var a = new Money(10m, "USD");
var b = new Money(10m, "USD");
Console.WriteLine(a == b);            // True: compares values, not references
Console.WriteLine(a);                 // Money { Amount = 10, Currency = USD }

var c = a with { Amount = 25m };      // copy with changes; a is unchanged
var (amount, currency) = c;           // deconstruct
```

You can add members and validation:

```csharp
public record Money(decimal Amount, string Currency)
{
    public string Currency { get; } = Currency.Length == 3
        ? Currency.ToUpperInvariant()
        : throw new ArgumentException("Use an ISO 4217 code", nameof(Currency));

    public static Money operator +(Money x, Money y) =>
        x.Currency == y.Currency
            ? x with { Amount = x.Amount + y.Amount }
            : throw new InvalidOperationException("Currency mismatch");
}
```

`record struct` gives you the same features as a value type: `public readonly record struct Point(double X, double Y);`

---

## 4. Structs

Use a `struct` when the type is **small** (roughly 16 bytes or less), **immutable**, logically a single value, and created in large numbers. Examples in the BCL: `int`, `DateTime`, `Guid`, `TimeSpan`, `Vector3`.

```csharp
public readonly struct Temperature(double celsius)
{
    public double Celsius { get; } = celsius;
    public double Fahrenheit => Celsius * 9 / 5 + 32;
}
```

- `readonly struct` guarantees immutability and lets the compiler avoid defensive copies.
- Structs can't be `null` unless written as `Temperature?` (which is `Nullable<Temperature>`).
- Large mutable structs cause subtle bugs (you mutate a copy). When in doubt, use a class or record.

---

## 5. Enums

```csharp
public enum OrderStatus { Pending, Paid, Shipped, Delivered, Cancelled }

[Flags]
public enum Permissions { None = 0, Read = 1, Write = 2, Delete = 4, All = Read | Write | Delete }

var status = OrderStatus.Paid;
string name = status.ToString();                        // "Paid"
var parsed = Enum.Parse<OrderStatus>("Shipped");
bool ok = Enum.TryParse<OrderStatus>("bogus", out _);   // false

var perms = Permissions.Read | Permissions.Write;
bool canWrite = perms.HasFlag(Permissions.Write);
```

Enums are just named integers. `(OrderStatus)42` is legal, so validate values that come from outside.

---

## 6. Interfaces

An interface is a contract. Interfaces are central to testable enterprise code: you depend on `IOrderRepository`, not on `SqlOrderRepository`.

```csharp
public interface IShape
{
    string Name { get; }
    double Area();
    double Perimeter();

    // Default interface method (use sparingly, mainly for evolving public APIs)
    string Describe() => $"{Name}: area {Area():F2}";
}

public interface IScalable
{
    IShape Scale(double factor);
}

public sealed class Circle(double radius) : IShape, IScalable
{
    public string Name => "Circle";
    public double Radius { get; } = radius;
    public double Area() => Math.PI * Radius * Radius;
    public double Perimeter() => 2 * Math.PI * Radius;
    public IShape Scale(double factor) => new Circle(Radius * factor);
}
```

### Static abstract members (generic math)

Interfaces can require static members, which enables generic algorithms over numeric types:

```csharp
static T SumAll<T>(IEnumerable<T> values) where T : INumber<T>
{
    T total = T.Zero;
    foreach (var v in values) total += v;
    return total;
}

SumAll([1, 2, 3]);         // int
SumAll([1.5m, 2.5m]);      // decimal
```

### Important BCL interfaces to know

| Interface | Meaning |
|---|---|
| `IEnumerable<T>` | Can be iterated with `foreach` |
| `ICollection<T>`, `IList<T>`, `IReadOnlyList<T>` | Collections with count / indexing |
| `IDisposable`, `IAsyncDisposable` | Has resources to release (Lesson 07) |
| `IEquatable<T>` | Type-safe equality |
| `IComparable<T>` | Natural ordering (for sorting) |
| `IParsable<T>` | Has a static `Parse`/`TryParse` |

---

## 7. Inheritance and polymorphism

C# supports single class inheritance and multiple interface implementation.

```csharp
public abstract class Employee(string name)
{
    public string Name { get; } = name;
    public abstract decimal MonthlyPay();                    // must override
    public virtual string Title => "Employee";               // may override
    public override string ToString() => $"{Title} {Name}: {MonthlyPay():C}";
}

public class SalariedEmployee(string name, decimal annual) : Employee(name)
{
    public override decimal MonthlyPay() => annual / 12;
}

public sealed class Manager(string name, decimal annual, decimal bonus)
    : SalariedEmployee(name, annual)
{
    public override string Title => "Manager";
    public override decimal MonthlyPay() => base.MonthlyPay() + bonus / 12;
}

List<Employee> staff = [new SalariedEmployee("Ann", 60_000), new Manager("Bo", 90_000, 12_000)];
foreach (var e in staff) Console.WriteLine(e);   // virtual dispatch
```

Key rules:
- Methods are **not virtual by default** (unlike Java). You must mark them `virtual` and the override must say `override`.
- `sealed` prevents further inheritance. **Seal classes by default**; it's safer and slightly faster.
- `new` on a member *hides* a base member instead of overriding it. Avoid it; it's almost always a mistake.

### Composition over inheritance

In enterprise code, deep inheritance hierarchies are a common source of pain. Prefer small interfaces plus composition (pass collaborators in through constructors). Use inheritance for genuine "is-a" relationships and framework extension points (e.g., `ControllerBase`, `BackgroundService`).

---

## 8. Equality: a quick but important tour

| Type | `==` by default | `Equals` by default |
|---|---|---|
| class | reference | reference |
| record | value | value |
| struct | not defined unless you define it | field-by-field value (via reflection, slow) |
| string | value | value |

If you need value equality on a class, implement `IEquatable<T>` and override `Equals` and `GetHashCode` (Visual Studio generates this: `Ctrl+.` > *Generate Equals and GetHashCode*). Or, more often, just use a record.

---

## 9. Choosing the right kind of type

| You need... | Use |
|---|---|
| An entity with identity and behavior that changes over time | `class` (often `sealed`) |
| An immutable data carrier, DTO, message, or value object | `record` |
| A tiny immutable value created in huge numbers | `readonly record struct` or `readonly struct` |
| A fixed set of named options | `enum` |
| A contract with multiple implementations, or a seam for testing | `interface` |
| Helpers with no state | `static class` |

> **Coming from Java:** Properties replace getters/setters. Records ≈ Java records but with `with` expressions and structs available. `sealed` ≈ `final`. Methods are non-virtual by default.
>
> **Coming from TypeScript:** Interfaces are nominal, not structural; a class must explicitly declare `: IShape`. Records give you the immutable-object-with-spread pattern (`with` ≈ `{...obj, x: 1}`).
>
> **Coming from Python:** No duck typing for interfaces. Properties ≈ `@property`. Records ≈ frozen `@dataclass`.

---

## Exercises

> **Worked solutions:** [solutions/03-types](solutions/03-types/README.md). Try each exercise yourself before you look.

1. **Library domain:** Model `Book` (record: Isbn, Title, Author, Year), `Member` (class with Id, Name, a private list of borrowed books, and `Borrow`/`Return` methods that enforce a max of 3 books), and `Library` (holds members and inventory). Throw meaningful exceptions on invalid operations.
2. **Shapes:** Implement `Rectangle`, `Square`, and `Triangle` for the `IShape` interface above. Put them in a `List<IShape>` and print each `Describe()`. Should `Square` inherit from `Rectangle`? Write two sentences on why or why not.
3. **Value object:** Build an `EmailAddress` `readonly record struct` that validates its input in a static `Create` method returning `EmailAddress?` (null when invalid). Show that two instances with the same value are equal.
4. **Payroll:** Extend the employee example with an `HourlyEmployee` and a `Contractor` that is *not* an `Employee` but implements an `IPayable` interface that `Employee` also implements. Compute total payroll over a `List<IPayable>`.
5. **Explore in VS:** Put the cursor on a `record` and press `F12` on `Equals` usages. Then use **ILSpy** or the **"Decompile"** option in VS (Go To Definition on a BCL type) to look at what the compiler generated for your record.

## Check yourself

1. What does `init` do compared to `set`? What does `required` add?
2. What three things does a `record` give you that a `class` doesn't?
3. Why are methods non-virtual by default in C#, and what keyword do you need to override?
4. When should you choose a struct over a class?
5. Why should most types be `internal` and `sealed` by default?

## Further reading

- Classes, structs, records: https://learn.microsoft.com/dotnet/csharp/fundamentals/object-oriented/
- Records: https://learn.microsoft.com/dotnet/csharp/language-reference/builtin-types/record
- Choosing between class and struct: https://learn.microsoft.com/dotnet/standard/design-guidelines/choosing-between-class-and-struct
