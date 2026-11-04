# Lesson 09: Under the Hood: the Runtime, Memory, and Span

**Goal:** Understand how .NET runs your code and manages memory, so you can write efficient code and reason about performance problems. Learn `Span<T>`, `Memory<T>`, pooling, and compilation options like ReadyToRun and Native AOT.

**Prerequisites:** Lesson 08
**Time:** about 3.5 hours

---

## 1. From source to execution

1. **Roslyn** compiles C# to **IL** inside an assembly (`.dll`).
2. At startup, the **CLR** loads assemblies and the **JIT** compiles each method to native code the first time it's called.
3. **Tiered compilation**: methods are first compiled quickly (tier 0), and hot methods are recompiled with full optimization (tier 1). **Dynamic PGO** (profile-guided optimization) uses runtime data to optimize the hot code further (inlining, devirtualization). This is why .NET apps get faster after warm-up.

### Compilation options

| Option | What it does | Use for |
|---|---|---|
| JIT (default) | Compile at runtime | Most apps; best peak performance |
| **ReadyToRun** (`<PublishReadyToRun>true</PublishReadyToRun>`) | Precompile IL to native code, still JIT-capable | Faster startup |
| **Native AOT** (`<PublishAot>true</PublishAot>`) | Compile everything ahead of time to a single native executable, no JIT | Fast startup, small memory, CLI tools, serverless, containers |

Native AOT has limits: no runtime code generation, restricted reflection, and some libraries aren't compatible. ASP.NET Core Minimal APIs support it (the `webapiaot` template). The compiler emits **trim/AOT warnings** when you use something incompatible; treat them seriously.

---

## 2. Stack and heap

| | Stack | Managed heap |
|---|---|---|
| What lives there | Local variables of value types, method call frames, references | Objects of reference types (`class`, arrays, strings, boxed values) |
| Allocation | Extremely cheap (move a pointer) | Cheap, but creates work for the GC |
| Freed | Automatically when the method returns | By the garbage collector |

Precisely: value types live **where they're declared**. A `struct` local is on the stack; a `struct` field of a class is inside that object on the heap.

### Boxing

Converting a value type to `object` (or an interface) allocates a heap copy, called **boxing**:

```csharp
int n = 42;
object boxed = n;           // allocation
int unboxed = (int)boxed;   // copy back

// Hidden boxing
var list = new ArrayList(); list.Add(1);            // old non-generic collections box. Use List<int>.
IComparable c = 5;                                  // boxing via interface
string s = string.Format("{0}", n);                 // boxes n (interpolation $"{n}" does NOT box)
```

Generics (`List<int>`) avoid boxing entirely, which is a big reason .NET generics are reified.

---

## 3. The garbage collector

The .NET GC is a **generational, compacting, tracing** collector.

- **Gen 0**: new objects. Collected very often and very fast.
- **Gen 1**: survived one collection. A buffer between 0 and 2.
- **Gen 2**: long-lived objects (caches, singletons). Collected rarely; full collections are expensive.
- **LOH (Large Object Heap)**: objects of 85,000 bytes or more (big arrays, big strings). Collected with Gen 2, not compacted by default.
- **POH (Pinned Object Heap)**: objects that must not move (for native interop).

Most objects die young. The GC is optimized for that, so short-lived small allocations are cheap. Performance problems come from:
- **Allocation rate** so high that Gen 0 GCs run constantly (lots of temporary strings, LINQ in hot loops, closures, boxing).
- **Mid-life crisis**: objects that live just long enough to reach Gen 2, then die.
- **LOH churn**: repeatedly allocating large arrays.

### GC modes

- **Workstation** (default for console/desktop) vs. **Server** (default for ASP.NET Core): server GC uses a heap per core and is tuned for throughput.
- **Concurrent/background GC** reduces pauses.
- **DATAS** (Dynamic Adaptation To Application Sizes), on by default for Server GC since .NET 9, adjusts heap count to the workload. That makes it memory-friendly in containers.

You almost never call `GC.Collect()`. If you think you need to, you probably have a different problem.

---

## 4. `Span<T>` and `ReadOnlySpan<T>`

A `Span<T>` is a **view over contiguous memory**: part of an array, a string, stack memory, or native memory. It doesn't allocate. Slicing is free.

```csharp
int[] data = [1, 2, 3, 4, 5, 6];
Span<int> middle = data.AsSpan(1, 4);   // view of [2, 3, 4, 5]
middle[0] = 99;                          // modifies data[1]

ReadOnlySpan<char> text = "key=value";
int eq = text.IndexOf('=');
ReadOnlySpan<char> key = text[..eq];        // no new string allocated
ReadOnlySpan<char> value = text[(eq + 1)..];

int number = int.Parse("abc123"[3..]);           // allocates a substring
int fast = int.Parse("abc123".AsSpan(3));        // no allocation
```

### Stack allocation

```csharp
Span<byte> buffer = stackalloc byte[256];   // on the stack: no GC at all
Random.Shared.NextBytes(buffer);
```

Keep `stackalloc` small (a few KB) to avoid stack overflow.

### A realistic example: parsing without allocations

```csharp
static (int Sum, int Count) SumCsvInts(ReadOnlySpan<char> line)
{
    int sum = 0, count = 0;
    foreach (Range r in line.Split(','))        // MemoryExtensions.Split: no string allocations
    {
        if (int.TryParse(line[r], out int v)) { sum += v; count++; }
    }
    return (sum, count);
}

Console.WriteLine(SumCsvInts("10,20,x,30"));   // (60, 3)
```

### Span rules (`ref struct`)

`Span<T>` is a **`ref struct`**: it can only live on the stack. So it can't be:
- a field in a class,
- boxed or captured in a lambda,
- used across an `await` (historically; C# 13 relaxed this so you can declare spans in async methods as long as they don't cross an `await`).

When you need a span-like thing that can be stored or used across awaits, use **`Memory<T>`** / **`ReadOnlyMemory<T>`** and call `.Span` when you need to process it.

---

## 5. Pooling

Reuse expensive objects instead of reallocating them.

```csharp
// ArrayPool: rent and return large buffers
byte[] buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
try
{
    int read = await stream.ReadAsync(buffer.AsMemory(0, 64 * 1024), ct);
    Process(buffer.AsSpan(0, read));
}
finally
{
    ArrayPool<byte>.Shared.Return(buffer);   // always return
}

// ObjectPool (Microsoft.Extensions.ObjectPool), e.g., for StringBuilder
var pool = new DefaultObjectPoolProvider().CreateStringBuilderPool();
var sb = pool.Get();
try { sb.Append("hello"); Console.WriteLine(sb); }
finally { pool.Return(sb); }
```

ASP.NET Core, `System.Text.Json`, and Kestrel use pooling heavily internally. You should reach for it only when a profiler shows allocation pressure (Lesson 24).

---

## 6. Strings and performance

- Strings are immutable; concatenating in a loop is O(n²). Use `StringBuilder`, `string.Join`, or `string.Create`.
- `$"..."` interpolation is compiled to efficient `DefaultInterpolatedStringHandler` code and doesn't box.
- Use `ReadOnlySpan<char>` APIs (`AsSpan()`, `MemoryExtensions`) for parsing.
- `SearchValues<T>` gives vectorized lookups for "any of these characters":
  ```csharp
  private static readonly SearchValues<char> s_separators = SearchValues.Create(",;|");
  int idx = text.AsSpan().IndexOfAny(s_separators);
  ```
- **UTF-8**: the web is UTF-8. `"hello"u8` gives a `ReadOnlySpan<byte>` literal without encoding at runtime.

---

## 7. Reflection, attributes, and source generators

**Reflection** inspects types at runtime:

```csharp
var type = typeof(Customer);
foreach (var prop in type.GetProperties())
    Console.WriteLine($"{prop.Name}: {prop.PropertyType.Name}");

var attr = type.GetCustomAttribute<TableAttribute>();
```

Reflection is flexible but slow and incompatible with trimming/AOT. Modern .NET increasingly uses **source generators**, which generate code at **compile time** instead. Examples you'll use:

- `System.Text.Json` source generation (`[JsonSerializable(typeof(Customer))]`)
- `[LoggerMessage]` high-performance logging (Lesson 12)
- `[GeneratedRegex]` compiled regular expressions
- Minimal API request delegate generator (for AOT)

```csharp
public static partial class Patterns
{
    [GeneratedRegex(@"^\d{5}(-\d{4})?$")]
    public static partial Regex UsZip();
}

bool ok = Patterns.UsZip().IsMatch("98052");
```

In Visual Studio you can see generated code under **Dependencies > Analyzers > (generator name)** in Solution Explorer.

---

## 8. Practical memory guidance for application developers

You don't need to optimize everything. In order of importance:

1. Write clear code first. Measure before optimizing (Lesson 24).
2. Avoid obvious waste in hot paths: LINQ in tight loops, repeated string concatenation, boxing, `ToList()` without need, loading a whole table to filter in memory.
3. Dispose `IDisposable`s. Unsubscribe events. Don't keep request data in static fields or unbounded caches (common memory leaks).
4. Use `Span<T>`, pooling, and `stackalloc` only where a profiler shows it matters.

> **Coming from C/C++:** `Span<T>` ≈ `std::span`, but bounds-checked and GC-safe. You get `unsafe` code and pointers if you really need them (`<AllowUnsafeBlocks>`), but you rarely do.
>
> **Coming from Java:** Generational GC is similar; the big differences are value types (structs), `Span<T>`, and no boxing in generics. Native AOT ≈ GraalVM native-image.
>
> **Coming from Go/Rust:** Native AOT gives you single-file native binaries. `ref struct` lifetime rules are a lightweight cousin of Rust's borrow checking.

---

## Exercises

> **Worked solutions:** [solutions/09-runtime](solutions/09-runtime/README.md). Try each exercise yourself before you look.

1. **Observe the GC:** Write a loop that allocates 10 million small strings. Run with `dotnet-counters monitor -n YourApp` (install with `dotnet tool install -g dotnet-counters`) and watch Gen 0/1/2 counts and allocation rate. Then rewrite to use a `StringBuilder` or spans and compare.
2. **Span parser:** Parse a 1-million-line log file (`2026-01-15T10:00:00Z|INFO|OrderService|Order 123 created`) to count messages per level and per service, first with `string.Split`, then with `ReadOnlySpan<char>` and `MemoryExtensions.Split`. Use Visual Studio's **Diagnostic Tools** window (Memory Usage) to compare allocations.
3. **Boxing hunt:** Find three places where boxing happens in this snippet and remove them:
   ```csharp
   object total = 0;
   foreach (var n in new ArrayList { 1, 2, 3 }) total = (int)total + (int)n;
   Console.WriteLine(string.Format("Total: {0}", total));
   ```
4. **Native AOT:** Create `dotnet new console --aot`. Publish with `dotnet publish -c Release -r win-x64`. Compare startup time and file size with a normal framework-dependent publish.
5. **Source-generated JSON:** Serialize a list of records with `System.Text.Json` using a `JsonSerializerContext` source generator. Find the generated code in Solution Explorer.

## Check yourself

1. What is tiered compilation, and why do .NET apps get faster after warm-up?
2. When is a value type stored on the heap?
3. What is boxing and how do generics avoid it?
4. Why can't a `Span<T>` be a field in a class? What do you use instead?
5. What are source generators, and why do they matter for Native AOT?

## Further reading

- Garbage collection fundamentals: https://learn.microsoft.com/dotnet/standard/garbage-collection/fundamentals
- Memory and spans: https://learn.microsoft.com/dotnet/standard/memory-and-spans/
- Native AOT: https://learn.microsoft.com/dotnet/core/deploying/native-aot/
- Stephen Toub's annual "Performance Improvements in .NET" posts: https://devblogs.microsoft.com/dotnet/
