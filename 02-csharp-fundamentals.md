# Lesson 02: C# Fundamentals

**Goal:** Learn the core syntax and type system of C# quickly, focusing on what is different from languages you already know.

**Prerequisites:** Lesson 01
**Time:** about 3 hours

---

## 1. Built-in types

C# has two kinds of types. This distinction matters more in C# than in most languages:

- **Value types** hold their data directly. Assignment copies the data. Examples: `int`, `double`, `bool`, `char`, `decimal`, `DateTime`, every `struct` and `enum`.
- **Reference types** hold a reference to an object on the heap. Assignment copies the reference. Examples: `string`, arrays, every `class`, `record`, `delegate`, `interface`-typed variable.

| C# keyword | .NET type | Size | Notes |
|---|---|---|---|
| `bool` | `System.Boolean` | 1 byte | `true`/`false`. No implicit conversion from `int`. |
| `byte` / `sbyte` | `Byte` / `SByte` | 1 | unsigned / signed |
| `short` / `ushort` | `Int16` / `UInt16` | 2 | |
| `int` / `uint` | `Int32` / `UInt32` | 4 | `int` is the default integer |
| `long` / `ulong` | `Int64` / `UInt64` | 8 | literal suffix `L`, `UL` |
| `nint` / `nuint` | `IntPtr` / `UIntPtr` | 4 or 8 | native-sized |
| `float` | `Single` | 4 | suffix `f` |
| `double` | `Double` | 8 | default floating point |
| `decimal` | `Decimal` | 16 | base-10, suffix `m`. **Use for money.** |
| `char` | `Char` | 2 | a UTF-16 code unit |
| `string` | `String` | ref | immutable, UTF-16 |
| `object` | `Object` | ref | base of everything |

```csharp
int count = 42;
long big = 9_000_000_000L;        // digit separators
double ratio = 0.75;
decimal price = 19.99m;           // 0.1m + 0.2m == 0.3m is true; with double it is false
char letter = 'A';
bool done = false;
var name = "Ada";                 // type inferred as string
const double Pi = 3.14159;        // compile-time constant
int hex = 0xFF, bin = 0b1010_1010;
```

**`var`** is static type inference, not dynamic typing. `var x = 5;` makes `x` an `int` forever. Use `var` when the type is obvious from the right-hand side.

### Integer overflow

By default, integer arithmetic **silently wraps**:

```csharp
int max = int.MaxValue;
int wrapped = max + 1;               // -2147483648, no error
int safe = checked(max + 1);         // throws OverflowException
```

You can enable checking for a whole project with `<CheckForOverflowUnderflow>true</CheckForOverflowUnderflow>`.

### Conversions

```csharp
int i = 10;
long l = i;                    // implicit widening: always safe
int back = (int)l;             // explicit cast: may lose data
double d = 3.9;
int truncated = (int)d;        // 3
int parsed = int.Parse("123");                 // throws on bad input
bool ok = int.TryParse("abc", out int value);  // false, value = 0. Preferred.
string s = 42.ToString();
```

`TryParse` with an `out` parameter is a pattern you'll see everywhere in .NET.

---

## 2. Strings

Strings are immutable reference types, but compared by **value** with `==`.

```csharp
string first = "Grace", last = "Hopper";

// Interpolation (use this almost always)
string full = $"{first} {last}";
string formatted = $"Price: {19.5m:C}, Ratio: {0.756:P1}, Padded: [{42,6}]";

// Verbatim strings (no escapes): great for Windows paths and regex
string path = @"C:\data\files\report.txt";

// Raw string literals (C# 11): no escaping at all, multi-line, indentation trimmed
string json = """
    {
      "name": "Ada",
      "langs": ["C#", "F#"]
    }
    """;

// Raw + interpolated: use $$ so single braces are literal and {{x}} interpolates
int id = 7;
string body = $$"""
    { "id": {{id}} }
    """;

// Common operations
bool has = full.Contains("Hop", StringComparison.OrdinalIgnoreCase);
string upper = full.ToUpperInvariant();
string[] parts = "a,b,,c".Split(',', StringSplitOptions.RemoveEmptyEntries);
string joined = string.Join(" | ", parts);
bool empty = string.IsNullOrWhiteSpace("   ");   // true
string sub = full[0..5];                          // "Grace" (ranges, see below)
```

Building strings in a loop? Use `StringBuilder` to avoid creating a new string each iteration:

```csharp
var sb = new StringBuilder();
for (int n = 0; n < 1000; n++) sb.Append(n).Append(',');
string result = sb.ToString();
```

**Always pass a `StringComparison`** when comparing user-visible or culture-sensitive strings. `Ordinal`/`OrdinalIgnoreCase` is right for identifiers, keys, and file paths.

---

## 3. Control flow

```csharp
// if / else
if (count > 10) Console.WriteLine("big");
else if (count > 5) Console.WriteLine("medium");
else Console.WriteLine("small");

// Conditional operator
string size = count > 10 ? "big" : "small";

// Loops
for (int n = 0; n < 3; n++) { }
while (count-- > 0) { }
do { } while (false);
foreach (var item in new[] { 1, 2, 3 }) { }

// switch statement (no fall-through: every non-empty case needs break/return)
switch (DateTime.Now.DayOfWeek)
{
    case DayOfWeek.Saturday:
    case DayOfWeek.Sunday:
        Console.WriteLine("Weekend");
        break;
    default:
        Console.WriteLine("Weekday");
        break;
}

// switch expression (preferred for producing a value; more in Lesson 05)
string kind = DateTime.Now.DayOfWeek switch
{
    DayOfWeek.Saturday or DayOfWeek.Sunday => "Weekend",
    _ => "Weekday"
};
```

---

## 4. Arrays, indices, and ranges

```csharp
int[] nums = [10, 20, 30, 40, 50];       // collection expression (C# 12)
int[] zeros = new int[5];                // default values: 0
int[,] grid = new int[3, 3];             // rectangular 2D array
int[][] jagged = [[1], [2, 3], [4, 5, 6]];

int last = nums[^1];          // 50: ^1 means "1 from the end"
int[] middle = nums[1..4];    // [20, 30, 40]: end is exclusive
int[] tail = nums[2..];       // [30, 40, 50]

Array.Sort(nums);
int idx = Array.IndexOf(nums, 30);
Console.WriteLine(nums.Length);
```

Arrays are fixed-size. For growable lists use `List<T>` (Lesson 04).

---

## 5. Methods

```csharp
// Expression-bodied method
static int Add(int a, int b) => a + b;

// Optional and named arguments
static string Greet(string name, string greeting = "Hello", bool shout = false)
{
    var text = $"{greeting}, {name}!";
    return shout ? text.ToUpper() : text;
}
Greet("Ada");
Greet("Ada", shout: true);

// params: variable number of arguments (C# 13 allows any collection type, e.g. ReadOnlySpan<T>)
static int Sum(params ReadOnlySpan<int> values)
{
    int total = 0;
    foreach (var v in values) total += v;
    return total;
}
Sum(1, 2, 3, 4);

// Tuples: lightweight multiple return values
static (int Min, int Max) MinMax(int[] values) => (values.Min(), values.Max());
var (min, max) = MinMax([3, 9, 1]);   // deconstruction
var mm = MinMax([3, 9, 1]);
Console.WriteLine(mm.Max);

// Local functions
static int Factorial(int n)
{
    return Inner(n);
    static int Inner(int k) => k <= 1 ? 1 : k * Inner(k - 1);
}
```

### Parameter passing: `ref`, `out`, `in`

By default, arguments are passed **by value**. For reference types, the *reference* is copied (so the method can mutate the object but can't make the caller's variable point at a different object).

```csharp
static void Increment(ref int x) => x++;        // caller's variable is modified
static bool TryHalve(int x, out int half)        // must assign before returning
{
    half = x / 2;
    return x % 2 == 0;
}
static float Length(in System.Numerics.Vector3 v) => v.Length(); // read-only reference: avoids copying big structs

int counter = 1;
Increment(ref counter);   // counter == 2
if (TryHalve(10, out var h)) Console.WriteLine(h);
```

Use `ref`/`out` sparingly in application code. Prefer returning tuples or records.

---

## 6. Value vs. reference semantics in action

This is the concept that trips people up most. Run this and predict each line before you do:

```csharp
var p1 = new PointStruct { X = 1 };
var p2 = p1;          // copies the whole struct
p2.X = 99;
Console.WriteLine(p1.X);   // 1

var c1 = new PointClass { X = 1 };
var c2 = c1;          // copies the reference: both point at the same object
c2.X = 99;
Console.WriteLine(c1.X);   // 99

struct PointStruct { public int X; }
class PointClass { public int X; }
```

Type declarations (like these `struct`/`class`) must come **after** top-level statements in `Program.cs`.

---

## 7. Namespaces and `using`

```csharp
using System.Text;                         // import a namespace
using Json = System.Text.Json.JsonSerializer;  // alias
using static System.Math;                  // import static members: Sqrt(2) instead of Math.Sqrt(2)

// File-scoped namespace (C# 10): one per file, no extra indentation. Use this style.
namespace Contoso.Billing;

public static class Invoice { }
```

**Global usings** apply to the whole project. Put them in one file (often `GlobalUsings.cs`):

```csharp
global using System.Text.Json;
```

Or in the `.csproj`: `<ItemGroup><Using Include="System.Text.Json" /></ItemGroup>`.

**Convention:** namespace matches folder path (`Contoso.Billing` lives in `Billing/`). Visual Studio offers to fix mismatches with `Ctrl+.`.

---

## 8. Naming conventions (the .NET style)

| Thing | Style | Example |
|---|---|---|
| Namespaces, types, methods, properties, events, constants | PascalCase | `OrderService`, `GetTotal()`, `MaxRetries` |
| Interfaces | `I` + PascalCase | `IOrderRepository` |
| Parameters, local variables | camelCase | `orderId` |
| Private fields | `_camelCase` | `_logger` |
| Async methods | suffix `Async` | `SaveChangesAsync()` |
| Type parameters | `T` or `TName` | `TKey`, `TValue` |

Braces go on their own line (Allman style). The `dotnet format` tool and `.editorconfig` enforce this (Lesson 10).

> **Coming from Java:** No checked exceptions. Methods are PascalCase. `string` is lowercase and is an alias for `System.String`. `==` on strings compares values. No `final` on locals (but see `readonly` and `const`).
>
> **Coming from JS/Python:** No truthiness: `if (count)` is a compile error; write `if (count > 0)`. Integer division truncates: `7 / 2 == 3`. Use `7 / 2.0` for 3.5.

---

## Exercises

> **Worked solutions:** [solutions/02-fundamentals](solutions/02-fundamentals/README.md). Try each exercise yourself before you look.

1. **Temperature table:** Print a table of Celsius values -40 to 100 in steps of 20 with Fahrenheit next to each, right-aligned using interpolation alignment (`{value,8:F1}`).
2. **FizzBuzz, idiomatically:** Write FizzBuzz using a `switch` expression on a tuple: `(n % 3, n % 5) switch { (0, 0) => "FizzBuzz", ... }`.
3. **Parse safely:** Read lines from `Console.ReadLine()` until the user types `done`. Use `int.TryParse` to collect valid numbers, ignore invalid ones, then print count, sum, min, max, and average (as `decimal`, 2 places).
4. **Value vs reference:** Write a method `void Reset(int[] arr)` that sets `arr = new int[3];` and another that sets `arr[0] = 0;`. Call both and explain the different outcomes. Then change the first to take `ref int[] arr` and explain again.
5. **Strings:** Write `bool IsPalindrome(string s)` that ignores case, spaces, and punctuation (`char.IsLetterOrDigit`).

## Check yourself

1. Why should you use `decimal` rather than `double` for money?
2. What does `var` mean in C#? Is it dynamic?
3. What does `nums[^2]` return for `[1, 2, 3, 4]`? What about `nums[1..^1]`?
4. When you pass a class instance to a method and the method changes a field, does the caller see it? What if the method assigns a new instance to the parameter?
5. What is the difference between `Parse` and `TryParse`, and which should you use for user input?

## Further reading

- C# tour: https://learn.microsoft.com/dotnet/csharp/tour-of-csharp/
- Built-in types: https://learn.microsoft.com/dotnet/csharp/language-reference/builtin-types/built-in-types
- Coding conventions: https://learn.microsoft.com/dotnet/csharp/fundamentals/coding-style/coding-conventions
