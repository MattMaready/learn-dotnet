# Lesson 07: Exceptions and Resource Management

**Goal:** Handle errors correctly, design your own exceptions, and release resources (files, connections, locks) deterministically with `IDisposable` and `using`.

**Prerequisites:** Lesson 06
**Time:** about 2.5 hours

---

## 1. Exception basics

```csharp
try
{
    var text = File.ReadAllText("config.json");
    var config = JsonSerializer.Deserialize<AppConfig>(text)
                 ?? throw new InvalidDataException("Config file was empty");
}
catch (FileNotFoundException ex)
{
    Console.Error.WriteLine($"Missing file: {ex.FileName}");
}
catch (JsonException ex) when (ex.LineNumber is not null)   // exception filter
{
    Console.Error.WriteLine($"Bad JSON at line {ex.LineNumber}");
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Unexpected: {ex}");
    throw;   // rethrow, preserving the original stack trace
}
finally
{
    Console.WriteLine("Always runs");
}
```

Key points:
- **Order matters**: catch specific exceptions first, general ones last.
- **`throw;`** rethrows and keeps the stack trace. **`throw ex;`** resets the stack trace. Never use `throw ex;`.
- **Exception filters** (`when`) decide whether to catch without unwinding the stack, which keeps debugging information intact.
- **`throw` is an expression**, so it works in `??`, `?:`, and switch arms.
- C# has **no checked exceptions**. Document what your public methods throw with `/// <exception cref="...">` XML comments.

### The exception hierarchy you'll actually use

| Exception | Throw it when |
|---|---|
| `ArgumentException`, `ArgumentNullException`, `ArgumentOutOfRangeException` | A caller passed a bad argument |
| `InvalidOperationException` | The object is in the wrong state for this call |
| `NotSupportedException` | The operation isn't supported by this implementation |
| `NotImplementedException` | Placeholder during development only. Should never ship. |
| `KeyNotFoundException` | Lookup by key failed |
| `TimeoutException` | An operation timed out |
| `OperationCanceledException` | Work was cancelled (Lesson 08) |
| `FormatException` | A string has the wrong format |

**Never throw** `Exception`, `SystemException`, `NullReferenceException`, or `IndexOutOfRangeException` yourself.

### Guard helpers (throw helpers)

.NET has static helpers that make guard clauses one-liners and automatically capture the parameter name:

```csharp
public Order(string customerId, int quantity, decimal unitPrice)
{
    ArgumentException.ThrowIfNullOrWhiteSpace(customerId);
    ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);
    ArgumentOutOfRangeException.ThrowIfNegative(unitPrice);
    ObjectDisposedException.ThrowIf(_disposed, this);
    ...
}
```

---

## 2. Designing custom exceptions

Create a custom exception when callers need to **catch it specifically** and respond differently.

```csharp
public class DomainException : Exception
{
    public string Code { get; }

    public DomainException(string code, string message, Exception? inner = null)
        : base(message, inner) => Code = code;
}

public sealed class InsufficientStockException(string sku, int requested, int available)
    : DomainException("stock.insufficient",
                      $"Requested {requested} of {sku} but only {available} available")
{
    public string Sku { get; } = sku;
    public int Requested { get; } = requested;
    public int Available { get; } = available;
}
```

Guidelines:
- Name ends with `Exception`.
- Carry structured data (properties), not just a message.
- Wrap lower-level exceptions with **`inner`** so the root cause isn't lost:
  `throw new PaymentFailedException("Gateway error", ex);`

---

## 3. Exceptions vs. results: a policy

Exceptions are relatively expensive (capturing a stack trace) and act like hidden `goto`s. Agree on a team policy. A common, sensible one:

| Situation | Approach |
|---|---|
| Programmer error (null arg, bad state) | Throw `Argument*Exception` / `InvalidOperationException`. Don't catch; fix the bug. |
| Infrastructure failure (DB down, network) | Let exceptions propagate. Handle with retries (Lesson 19) or a global handler (Lesson 14). |
| Expected business outcome (validation failure, not found, rule violation) | Return a `Result`, `bool TryX(out ...)`, or nullable. |

**Don't catch exceptions you can't handle.** A `catch (Exception) { }` that swallows errors is one of the worst bugs you can ship. Catch at boundaries: the top of a request (ASP.NET Core does this for you), a background job loop, or a `Main` method, where you log and decide what to do.

---

## 4. Resource management: `IDisposable`

.NET has a garbage collector for memory, but **not** for unmanaged resources like file handles, sockets, database connections, and OS locks. Those must be released deterministically. Types holding them implement `IDisposable`:

```csharp
public interface IDisposable
{
    void Dispose();
}
```

### `using` statements and declarations

```csharp
// using statement: Dispose() is called at the end of the block, even if an exception occurs
using (var reader = new StreamReader("data.txt"))
{
    Console.WriteLine(reader.ReadLine());
}

// using declaration (preferred): Dispose() is called at the end of the enclosing scope
using var writer = new StreamWriter("out.txt");
writer.WriteLine("hello");
// writer.Dispose() runs automatically when the method ends
```

`using` compiles to a `try/finally`. If you see an `IDisposable` you created, it almost always belongs in a `using`. Visual Studio's analyzer **CA2000** warns you when you forget.

**Exception:** objects whose lifetime is managed by dependency injection (Lesson 12). The container disposes them; you don't.

### Async disposal

Some resources need async cleanup (flushing a network stream, closing a DB connection):

```csharp
await using var connection = new SqlConnection(connectionString);
await connection.OpenAsync();
```

### Implementing `IDisposable`

For most classes, you're just wrapping other disposables. The simple pattern:

```csharp
public sealed class ReportExporter : IDisposable
{
    private readonly StreamWriter _writer;
    private bool _disposed;

    public ReportExporter(string path) => _writer = new StreamWriter(path);

    public void Write(string line)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _writer.WriteLine(line);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _writer.Dispose();
        _disposed = true;
    }
}
```

For async cleanup, implement `IAsyncDisposable` with `ValueTask DisposeAsync()`.

The full "dispose pattern" with a finalizer (`~ClassName()`) and `Dispose(bool disposing)` is only needed when your class **directly owns an unmanaged handle**. That's rare; use `SafeHandle` instead if you ever need it.

### Disposable as a scope

`IDisposable` is also used for "undo on exit" patterns, like logging scopes and timing:

```csharp
public readonly struct TimingScope(string name) : IDisposable
{
    private readonly long _start = Stopwatch.GetTimestamp();
    public void Dispose() =>
        Console.WriteLine($"{name}: {Stopwatch.GetElapsedTime(_start).TotalMilliseconds:F1} ms");
}

using (new TimingScope("load"))
{
    Thread.Sleep(50);
}
```

---

## 5. Unhandled exceptions and crash diagnostics

- In console apps, an unhandled exception terminates the process. Hook `AppDomain.CurrentDomain.UnhandledException` to log before dying.
- In ASP.NET Core, the framework catches exceptions per request; you configure the response (Lesson 14).
- In background services, an unhandled exception in `ExecuteAsync` **stops the host** by default (Lesson 20).
- Debugging tip: in Visual Studio's **Exception Settings** (`Ctrl+Alt+E`), enable breaking on thrown CLR exceptions to see the exact throw site, even for caught exceptions.

> **Coming from Java:** No checked exceptions, no `throws` clauses. `using` ≈ try-with-resources. `IDisposable` ≈ `AutoCloseable`. `finally` behaves the same.
>
> **Coming from Python:** `using` ≈ `with`. `IDisposable` ≈ context manager (`__exit__`). Exception filters (`when`) are something Python doesn't have.
>
> **Coming from Go:** C# uses exceptions for infrastructure errors, but the Result pattern (Lesson 06) gives you Go-like explicit error values for business logic.

---

## Exercises

> **Worked solutions:** [solutions/07-exceptions](solutions/07-exceptions/README.md). Try each exercise yourself before you look.

1. **CSV importer:** Write `CsvImporter` that reads a file line by line with `StreamReader`, parses each row into a record, and collects row-level errors (line number + message) instead of stopping on the first bad row. Throw only if the file can't be opened. Ensure the reader is always disposed.
2. **Custom exception:** Add `InsufficientStockException` to an `Inventory` class. Write calling code that catches *only* that exception and offers the available quantity instead.
3. **Disposable lock helper:** Write a `SemaphoreSlim` extension `Task<IDisposable> LockAsync(this SemaphoreSlim s)` that waits and returns an object that releases the semaphore on `Dispose`. Use it with `using (await sem.LockAsync()) { ... }`.
4. **Investigate `throw ex`:** Write a three-level call chain that throws at the bottom. Catch and rethrow in the middle once with `throw;` and once with `throw ex;`. Compare the stack traces.
5. **Analyzer:** Enable `<AnalysisLevel>latest-recommended</AnalysisLevel>` in a project and fix any CA2000 / CA1816 warnings that appear.

## Check yourself

1. Why is `throw;` preferred over `throw ex;`?
2. What does an exception filter (`when`) give you that an `if` inside the `catch` doesn't?
3. Does the garbage collector close file handles? Why do we need `IDisposable`?
4. What's the difference between a `using` statement and a `using` declaration?
5. Describe a sensible policy for when to throw versus return a result.

## Further reading

- Best practices for exceptions: https://learn.microsoft.com/dotnet/standard/exceptions/best-practices-for-exceptions
- Implementing Dispose: https://learn.microsoft.com/dotnet/standard/garbage-collection/implementing-dispose
- Implementing DisposeAsync: https://learn.microsoft.com/dotnet/standard/garbage-collection/implementing-disposeasync
