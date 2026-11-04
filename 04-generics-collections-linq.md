# Lesson 04: Generics, Collections, and LINQ

**Goal:** Write reusable generic code, pick the right collection for each job, and query data fluently with LINQ, the feature most developers coming to C# end up loving most.

**Prerequisites:** Lesson 03
**Time:** about 4 hours

---

## 1. Generics

Generics let you write type-safe code once for many types. Unlike Java, .NET generics are **reified**: `List<int>` really stores `int`s with no boxing, and you can inspect `T` at runtime.

```csharp
public sealed class Result<T>
{
    public T? Value { get; }
    public string? Error { get; }
    public bool IsSuccess => Error is null;

    private Result(T? value, string? error) => (Value, Error) = (value, error);

    public static Result<T> Ok(T value) => new(value, null);
    public static Result<T> Fail(string error) => new(default, error);
}

var r = Result<int>.Ok(42);
```

### Generic methods and type inference

```csharp
static T Max<T>(T a, T b) where T : IComparable<T> => a.CompareTo(b) >= 0 ? a : b;

Max(3, 7);              // T inferred as int
Max("apple", "pear");   // T inferred as string
```

### Constraints

| Constraint | Meaning |
|---|---|
| `where T : class` | reference type |
| `where T : struct` | non-nullable value type |
| `where T : notnull` | non-nullable type |
| `where T : new()` | has a public parameterless constructor |
| `where T : SomeBase` | derives from `SomeBase` |
| `where T : ISomething` | implements the interface |
| `where T : INumber<T>` | generic math (Lesson 03) |
| `where T : allows ref struct` | may be a `ref struct` like `Span<T>` (C# 13) |

```csharp
public interface IEntity { Guid Id { get; } }

public class InMemoryRepository<T> where T : class, IEntity
{
    private readonly Dictionary<Guid, T> _items = [];
    public void Add(T item) => _items[item.Id] = item;
    public T? Find(Guid id) => _items.GetValueOrDefault(id);
    public IReadOnlyCollection<T> All() => _items.Values;
}
```

### Variance (`in` and `out`)

```csharp
IEnumerable<string> strings = ["a", "b"];
IEnumerable<object> objects = strings;           // OK: IEnumerable<out T> is covariant

Action<object> printAny = o => Console.WriteLine(o);
Action<string> printString = printAny;           // OK: Action<in T> is contravariant
```

You'll mostly *consume* variance rather than declare it. Just know why the above compiles while `List<object> l = new List<string>()` does not.

---

## 2. Collections

All in `System.Collections.Generic` (imported by default) unless noted.

| Type | Use when | Lookup | Add |
|---|---|---|---|
| `T[]` | Fixed size, max performance | O(1) by index | n/a |
| `List<T>` | **Default** ordered, growable list | O(1) index, O(n) search | O(1) amortized |
| `Dictionary<TKey,TValue>` | **Default** key-to-value map | O(1) | O(1) |
| `HashSet<T>` | Unique items, fast "contains" | O(1) | O(1) |
| `Queue<T>` / `Stack<T>` | FIFO / LIFO | | O(1) |
| `PriorityQueue<TElement,TPriority>` | Process by priority | O(log n) dequeue | O(log n) |
| `SortedDictionary<K,V>` / `SortedSet<T>` | Keep keys sorted | O(log n) | O(log n) |
| `LinkedList<T>` | Frequent insert/remove in the middle (rare) | O(n) | O(1) at node |
| `ImmutableList<T>`, `ImmutableDictionary<K,V>` | Thread-safe snapshots (`System.Collections.Immutable`) | | returns new collection |
| `FrozenDictionary<K,V>`, `FrozenSet<T>` | Built once, read many times, fastest lookups (`System.Collections.Frozen`) | O(1), very fast | n/a |
| `ConcurrentDictionary<K,V>`, `ConcurrentQueue<T>` | Multi-threaded access (`System.Collections.Concurrent`) | | |

```csharp
// List<T>
List<string> names = ["Ada", "Linus", "Grace"];
names.Add("Barbara");
names.Insert(0, "Alan");
names.Remove("Linus");
names.Sort();
bool hasAda = names.Contains("Ada");

// Dictionary<TKey,TValue>
var stock = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
    ["apple"] = 10,
    ["pear"] = 4,
};
stock["kiwi"] = 7;                         // add or overwrite
if (stock.TryGetValue("APPLE", out var qty)) Console.WriteLine(qty);   // 10 (case-insensitive)
stock.TryAdd("pear", 99);                  // false, unchanged
foreach (var (fruit, count) in stock) Console.WriteLine($"{fruit}: {count}");

// HashSet<T>
var seen = new HashSet<int> { 1, 2, 3 };
bool added = seen.Add(2);                  // false: already present
seen.IntersectWith([2, 3, 4]);             // {2, 3}

// Collection expressions + spread (C# 12)
int[] a = [1, 2];
int[] b = [3, 4];
List<int> all = [..a, ..b, 5];             // [1, 2, 3, 4, 5]
```

### Exposing collections from your types

Don't hand out your internal mutable list. Expose a read-only view:

```csharp
public class Order
{
    private readonly List<OrderLine> _lines = [];
    public IReadOnlyList<OrderLine> Lines => _lines;
    public void AddLine(OrderLine line) { /* validate */ _lines.Add(line); }
}
public record OrderLine(string Sku, int Quantity, decimal UnitPrice);
```

**Parameter types:** accept the most general interface you need (`IEnumerable<T>`, `IReadOnlyCollection<T>`); return the most specific useful read-only type (`IReadOnlyList<T>`).

---

## 3. Iterators and `yield`

`IEnumerable<T>` is lazy: items are produced on demand. `yield return` lets you write lazy sequences easily:

```csharp
static IEnumerable<long> Fibonacci()
{
    long a = 0, b = 1;
    while (true)
    {
        yield return a;
        (a, b) = (b, a + b);
    }
}

foreach (var f in Fibonacci().Take(10)) Console.Write($"{f} ");
```

Nothing runs until you iterate. This is the foundation for LINQ.

---

## 4. LINQ (Language Integrated Query)

LINQ is a set of extension methods on `IEnumerable<T>` (in `System.Linq`) that let you filter, project, group, join, and aggregate any sequence. The same syntax queries databases through EF Core (Lesson 15), where it is translated to SQL.

Sample data used below:

```csharp
public record Employee(int Id, string Name, string Dept, decimal Salary, DateOnly Hired);

List<Employee> employees =
[
    new(1, "Ann",   "Eng",   120_000, new(2019, 3, 1)),
    new(2, "Bo",    "Eng",    95_000, new(2022, 7, 15)),
    new(3, "Cy",    "Sales",  70_000, new(2021, 1, 10)),
    new(4, "Di",    "Sales",  82_000, new(2018, 11, 5)),
    new(5, "Ed",    "HR",     65_000, new(2023, 5, 20)),
];
```

### The core operators

```csharp
// Filter and project
var engNames = employees
    .Where(e => e.Dept == "Eng")
    .Select(e => e.Name)
    .ToList();                                     // ["Ann", "Bo"]

// Sort
var bySalary = employees.OrderByDescending(e => e.Salary).ThenBy(e => e.Name);

// Single-element
var first = employees.First(e => e.Salary > 100_000);         // throws if none
var maybe = employees.FirstOrDefault(e => e.Dept == "Legal"); // null if none
var only = employees.Single(e => e.Id == 3);                  // throws if 0 or >1

// Quantifiers and aggregates
bool anyHr = employees.Any(e => e.Dept == "HR");
bool allPaid = employees.All(e => e.Salary > 0);
decimal total = employees.Sum(e => e.Salary);
decimal avg = employees.Average(e => e.Salary);
var topEarner = employees.MaxBy(e => e.Salary);

// Grouping
var byDept = employees
    .GroupBy(e => e.Dept)
    .Select(g => new { Dept = g.Key, Count = g.Count(), Avg = g.Average(e => e.Salary) });

foreach (var d in byDept) Console.WriteLine($"{d.Dept}: {d.Count} people, avg {d.Avg:C0}");

// Counting by key (.NET 9+)
foreach (var (dept, count) in employees.CountBy(e => e.Dept))
    Console.WriteLine($"{dept}: {count}");

// Lookups and dictionaries
Dictionary<int, Employee> byId = employees.ToDictionary(e => e.Id);
ILookup<string, Employee> lookup = employees.ToLookup(e => e.Dept);

// Paging
var page2 = employees.OrderBy(e => e.Id).Skip(2).Take(2);

// Chunking and set operations
foreach (var batch in employees.Chunk(2)) { /* process 2 at a time */ }
var deptNames = employees.Select(e => e.Dept).Distinct();
var newest = employees.DistinctBy(e => e.Dept);

// Index with Select or Index() (.NET 9+)
foreach (var (index, e) in employees.Index()) Console.WriteLine($"{index}: {e.Name}");
```

### Joins

```csharp
public record Dept(string Code, string Manager);
List<Dept> depts = [new("Eng", "Ann"), new("Sales", "Di")];

// Inner join
var withManager = employees.Join(depts,
    e => e.Dept, d => d.Code,
    (e, d) => new { e.Name, d.Manager });

// Left join (.NET 10 adds LeftJoin directly)
var withManagerOrNone = employees.LeftJoin(depts,
    e => e.Dept, d => d.Code,
    (e, d) => new { e.Name, Manager = d?.Manager ?? "(none)" });
```

### Query syntax

LINQ also has a SQL-like syntax. It compiles to the same method calls. Most teams use method syntax, but query syntax reads better for joins and `let`:

```csharp
var query =
    from e in employees
    join d in depts on e.Dept equals d.Code
    let years = DateTime.Today.Year - e.Hired.Year
    where years >= 3
    orderby e.Salary descending
    select new { e.Name, d.Manager, years };
```

### Deferred execution: the most important LINQ concept

Most LINQ operators don't run when you call them. They build a pipeline that runs when you **enumerate** it (`foreach`, `ToList()`, `Count()`, `First()`, ...).

```csharp
var nums = new List<int> { 1, 2, 3 };
var evens = nums.Where(n => { Console.WriteLine($"checking {n}"); return n % 2 == 0; });

nums.Add(4);                         // modifies the source BEFORE enumeration
Console.WriteLine(evens.Count());    // runs now; prints "checking" 4 times; result 2
Console.WriteLine(evens.Count());    // runs AGAIN: 4 more "checking" lines
```

Rules of thumb:
- Call `.ToList()` / `.ToArray()` when you'll iterate a result more than once, or to "freeze" it.
- Don't call `.ToList()` in the middle of a chain without reason; it allocates.
- Beware **multiple enumeration** of an `IEnumerable<T>` parameter; Visual Studio warns you (CA1851).

### `IEnumerable<T>` vs. `IQueryable<T>`

- `IEnumerable<T>` LINQ runs **in memory**, using compiled delegates.
- `IQueryable<T>` LINQ builds an **expression tree** that a provider (EF Core) translates to SQL.

This distinction becomes critical in Lesson 15. Calling `.AsEnumerable()` or `.ToList()` too early on a database query pulls the entire table into memory.

> **Coming from Java:** LINQ ≈ Streams, but works on any `IEnumerable` without `.stream()`, has query syntax, and is far more pervasive in the ecosystem.
>
> **Coming from JS:** `Where` = `filter`, `Select` = `map`, `Aggregate` = `reduce`, `Any` = `some`, `All` = `every`, `SelectMany` = `flatMap`. But LINQ is lazy; JS array methods are eager.
>
> **Coming from Python:** LINQ ≈ comprehensions + `itertools`, and lazy like generator expressions.

---

## Exercises

> **Worked solutions:** [solutions/04-linq](solutions/04-linq/README.md). Try each exercise yourself before you look.

Use the `employees` data (add 15 more rows of your own).

1. **Report:** For each department, print the department name, headcount, total salary, highest earner's name, and average tenure in years. Order by total salary descending.
2. **Generic cache:** Write `class LruCache<TKey, TValue> where TKey : notnull` with a capacity, `TryGet`, and `Set`, evicting the least recently used item. (Hint: `Dictionary<TKey, LinkedListNode<...>>` + `LinkedList<...>`.)
3. **Word frequency:** Read a large text file (e.g., a Project Gutenberg book). Print the 20 most common words, ignoring case and punctuation, excluding a stop-word `HashSet<string>`. Do it in a single LINQ pipeline.
4. **Write your own operator:** Implement `static IEnumerable<T> WhereNot<T>(this IEnumerable<T> source, Func<T, bool> predicate)` using `yield return`. (Extension methods are covered in Lesson 05; the `this` keyword on the first parameter is all you need.) Prove it's lazy with a `Console.WriteLine` inside the predicate.
5. **Deferred execution bug hunt:** Write a short program where deferred execution causes a surprising result (e.g., a query over a list that is later cleared). Fix it with `ToList()`.

## Check yourself

1. What does "reified generics" mean, and why does it matter for `List<int>`?
2. When would you choose `HashSet<T>` over `List<T>`? `FrozenDictionary` over `Dictionary`?
3. What is deferred execution? Name three operators that trigger execution.
4. What's the difference between `First`, `FirstOrDefault`, and `Single`?
5. Why is `IQueryable<T>` different from `IEnumerable<T>`?

## Further reading

- Generics: https://learn.microsoft.com/dotnet/csharp/fundamentals/types/generics
- Collections: https://learn.microsoft.com/dotnet/standard/collections/
- LINQ overview: https://learn.microsoft.com/dotnet/csharp/linq/
- 101 LINQ samples (classic): https://github.com/dotnet/try-samples/tree/main/101-linq-samples
