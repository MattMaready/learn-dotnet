# Lesson 08: Async, Await, and Concurrency

**Goal:** Master `async`/`await`, the backbone of every scalable .NET service. Learn cancellation, parallelism, thread safety, and producer/consumer patterns with channels.

**Prerequisites:** Lesson 07
**Time:** about 5 hours (this is a crucial lesson; don't rush it)

---

## 1. Why async?

A web server has a limited pool of threads. If a request thread **blocks** while waiting on a database or HTTP call, that thread does nothing useful. Under load, the pool runs out and the server stalls.

`async`/`await` lets a method **give its thread back** while waiting on I/O and resume later when the result is ready. One thread can serve many concurrent requests.

- **I/O-bound work** (DB, HTTP, files, queues): use `async`/`await`. No extra threads needed.
- **CPU-bound work** (image processing, number crunching): use parallelism (`Parallel`, `Task.Run`) to use more cores.

---

## 2. `Task` and `async`/`await`

```csharp
public async Task<string> GetTitleAsync(HttpClient http, string url)
{
    string html = await http.GetStringAsync(url);     // thread is released while waiting
    int start = html.IndexOf("<title>") + 7;
    int end = html.IndexOf("</title>");
    return html[start..end];
}
```

- `Task` represents an operation that will complete in the future. `Task<T>` also produces a value.
- `await` pauses the method until the task completes, without blocking the thread, then unwraps the result (or rethrows its exception).
- An `async` method returns `Task`, `Task<T>`, `ValueTask`, `ValueTask<T>`, or `IAsyncEnumerable<T>`.
- **Naming:** async methods end in `Async`.

### What the compiler does

The compiler rewrites an `async` method into a **state machine**. Each `await` is a point where the method can suspend. When the awaited task completes, a continuation resumes the method where it left off, possibly on a different thread. You write sequential-looking code; the compiler writes the callbacks.

### Async all the way

Once you call an async method, the caller should also be async, all the way up to the entry point (`Main`, a controller action, a minimal API handler, a `BackgroundService`). These are **bugs**:

```csharp
var result = GetTitleAsync(http, url).Result;          // BAD: blocks a thread; can deadlock
GetTitleAsync(http, url).Wait();                        // BAD: same
var x = GetTitleAsync(http, url).GetAwaiter().GetResult(); // BAD (only acceptable in rare legacy sync entry points)
```

### Never use `async void`

```csharp
async void FireAndForget() { ... }   // BAD: exceptions crash the process, can't be awaited
```

The only legitimate use of `async void` is UI event handlers. Everywhere else return `Task`.

---

## 3. Running things concurrently

`await` one by one runs sequentially. Start the tasks first, then await them together to run concurrently:

```csharp
// Sequential: ~3 seconds total
var a = await SlowAsync(1);
var b = await SlowAsync(1);
var c = await SlowAsync(1);

// Concurrent: ~1 second total
Task<int> ta = SlowAsync(1), tb = SlowAsync(1), tc = SlowAsync(1);
int[] results = await Task.WhenAll(ta, tb, tc);

// First one wins
Task<int> winner = await Task.WhenAny(ta, tb);

// Process as each completes (.NET 9+)
await foreach (var done in Task.WhenEach(ta, tb, tc))
    Console.WriteLine(await done);

static async Task<int> SlowAsync(int seconds)
{
    await Task.Delay(TimeSpan.FromSeconds(seconds));
    return seconds;
}
```

### Limiting concurrency

Don't fire 10,000 HTTP requests at once. Use `Parallel.ForEachAsync` with a limit:

```csharp
await Parallel.ForEachAsync(urls,
    new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = ct },
    async (url, token) =>
    {
        var body = await http.GetStringAsync(url, token);
        Console.WriteLine($"{url}: {body.Length}");
    });
```

---

## 4. Cancellation

Long-running operations should accept a `CancellationToken` and pass it down. In ASP.NET Core, the framework gives you a token that fires when the client disconnects.

```csharp
public async Task<Report> BuildReportAsync(int year, CancellationToken cancellationToken = default)
{
    var orders = await _db.Orders.Where(o => o.Year == year).ToListAsync(cancellationToken);

    foreach (var order in orders)
    {
        cancellationToken.ThrowIfCancellationRequested();   // check in CPU loops
        // ...
    }
    return new Report(...);
}

// Caller with a timeout
using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
try
{
    var report = await BuildReportAsync(2026, cts.Token);
}
catch (OperationCanceledException)
{
    Console.WriteLine("Timed out");
}
```

**Rule:** every public async method in an enterprise codebase takes a `CancellationToken` as its last parameter. Analyzer **CA2016** reminds you to forward it.

---

## 5. `ValueTask`, `ConfigureAwait`, and async streams

### `ValueTask<T>`

Avoids allocating a `Task` when the result is often available synchronously (e.g., a cache hit). Rules: await it exactly once, and don't await it concurrently. When in doubt, use `Task`.

```csharp
public ValueTask<Product?> GetAsync(int id) =>
    _cache.TryGetValue(id, out var p) ? ValueTask.FromResult<Product?>(p) : new(LoadAsync(id));
```

### `ConfigureAwait(false)`

After an `await`, code normally resumes on the captured "synchronization context" (the UI thread in desktop apps). ASP.NET Core has **no** synchronization context, so this doesn't matter in app code there. In **reusable libraries** that could be called from UI apps, use `await x.ConfigureAwait(false);` to avoid deadlocks and overhead.

### `IAsyncEnumerable<T>`: async streams

```csharp
public async IAsyncEnumerable<LogLine> ReadLogAsync(string path,
    [EnumeratorCancellation] CancellationToken ct = default)
{
    using var reader = new StreamReader(path);
    while (await reader.ReadLineAsync(ct) is { } line)
        yield return LogLine.Parse(line);
}

await foreach (var line in ReadLogAsync("app.log", ct))
{
    if (line.Level == "ERROR") Console.WriteLine(line);
}
```

EF Core, gRPC streaming, and ASP.NET Core response streaming all use `IAsyncEnumerable<T>`.

---

## 6. CPU-bound parallelism

```csharp
// Data parallelism
Parallel.For(0, images.Length, i => images[i] = Resize(images[i]));
Parallel.ForEach(files, file => Process(file));

// PLINQ
var primes = Enumerable.Range(2, 5_000_000).AsParallel().Where(IsPrime).Count();

// Offload CPU work from an async context (e.g., in a desktop UI). Not needed in ASP.NET Core request code.
var hash = await Task.Run(() => ComputeExpensiveHash(data));
```

**In ASP.NET Core, don't wrap synchronous code in `Task.Run` just to make it "async."** It uses a second thread pool thread for no benefit.

---

## 7. Thread safety

When multiple threads touch the same mutable data, you need synchronization.

```csharp
// Race condition
int count = 0;
Parallel.For(0, 100_000, _ => count++);
Console.WriteLine(count);   // less than 100,000!

// Fix 1: atomic operations
int safeCount = 0;
Parallel.For(0, 100_000, _ => Interlocked.Increment(ref safeCount));

// Fix 2: lock (C# 13 Lock type)
private readonly Lock _gate = new();
lock (_gate) { _balance -= amount; }

// Fix 3: concurrent collections
var cache = new ConcurrentDictionary<string, Product>();
var product = cache.GetOrAdd("sku-1", key => LoadProduct(key));
```

- **You cannot `await` inside a `lock`.** For async code, use `SemaphoreSlim`:
  ```csharp
  private readonly SemaphoreSlim _mutex = new(1, 1);

  await _mutex.WaitAsync(ct);
  try { await SaveAsync(ct); }
  finally { _mutex.Release(); }
  ```
- **Best fix of all:** avoid shared mutable state. Use immutable data, message passing (channels), or per-request state.

---

## 8. Channels: producer/consumer

`System.Threading.Channels` provides fast, async-friendly queues. They're the backbone of in-process background processing (Lesson 20).

```csharp
var channel = Channel.CreateBounded<WorkItem>(new BoundedChannelOptions(100)
{
    FullMode = BoundedChannelFullMode.Wait   // back-pressure: producers wait when full
});

// Producer
var producer = Task.Run(async () =>
{
    for (int i = 0; i < 1_000; i++)
        await channel.Writer.WriteAsync(new WorkItem(i));
    channel.Writer.Complete();
});

// Multiple consumers
var consumers = Enumerable.Range(0, 4).Select(id => Task.Run(async () =>
{
    await foreach (var item in channel.Reader.ReadAllAsync())
        Console.WriteLine($"consumer {id} handled {item.Id}");
}));

await Task.WhenAll([producer, ..consumers]);

record WorkItem(int Id);
```

---

## 9. Common async mistakes (checklist)

| Mistake | Fix |
|---|---|
| `.Result` / `.Wait()` | `await` |
| `async void` | `async Task` |
| Forgetting to `await` a task (fire-and-forget) | `await` it, or hand it to a background queue (Lesson 20). Compiler warning CS4014 helps. |
| Not passing `CancellationToken` | Add a parameter and forward it |
| `await` in a loop when calls are independent | `Task.WhenAll` or `Parallel.ForEachAsync` |
| `Task.Run` in ASP.NET Core request code | Call the async API directly |
| `lock` around `await` | `SemaphoreSlim` |
| Sharing a `DbContext` across concurrent tasks | One `DbContext` per unit of work (Lesson 15) |

> **Coming from JavaScript:** `Task` ≈ `Promise`, `Task.WhenAll` ≈ `Promise.all`, `Task.WhenAny` ≈ `Promise.race`. But .NET is multi-threaded: continuations can run on different threads, so shared state needs real synchronization.
>
> **Coming from Python:** `async`/`await` ≈ asyncio, but there's no event loop to manage and no GIL; CPU parallelism is real.
>
> **Coming from Java:** `Task` ≈ `CompletableFuture`. Virtual threads solve the same problem differently; in .NET, `async`/`await` is the established model throughout the stack.
>
> **Coming from Go:** channels ≈ `System.Threading.Channels`. `Task.Run` ≈ `go`, but prefer `async` I/O over spawning tasks.

---

## Exercises

> **Worked solutions:** [solutions/08-async](solutions/08-async/README.md). Try each exercise yourself before you look.

1. **Concurrent downloader:** Given a list of 20 URLs, download them with at most 4 concurrent requests, print each size as it completes, support Ctrl+C cancellation (`Console.CancelKeyPress` → `cts.Cancel()`), and enforce a 10-second overall timeout.
2. **Async file stats:** Write `IAsyncEnumerable<(string Path, long Lines)> CountLinesAsync(string folder)` that streams line counts for every `.cs` file in a folder tree. Consume it with `await foreach`.
3. **Race and fix:** Simulate a bank account withdrawing concurrently from 50 tasks. Show the race, then fix it three ways: `lock`, `Interlocked.CompareExchange` loop, and `SemaphoreSlim`. Benchmark them with `Stopwatch`.
4. **Pipeline:** Build a 3-stage channel pipeline: stage 1 reads lines from a big file, stage 2 parses them (2 workers), stage 3 aggregates totals. Use bounded channels and complete each stage correctly.
5. **Deadlock demo (optional):** In a WinForms or WPF app, call `.Result` on an async method from a button click and watch the UI freeze. Fix it with `async void` event handler + `await`, then explain why `ConfigureAwait(false)` in the library would also have avoided it.

## Check yourself

1. Why does `async`/`await` improve scalability for I/O-bound work but not CPU-bound work?
2. Why is `async void` dangerous?
3. How do you run three independent async calls at the same time and wait for all?
4. Why can't you `await` inside a `lock`, and what do you use instead?
5. What is back-pressure, and how does a bounded channel provide it?

## Further reading

- Asynchronous programming: https://learn.microsoft.com/dotnet/csharp/asynchronous-programming/
- Async guidance (David Fowler): https://github.com/davidfowl/AspNetCoreDiagnosticScenarios/blob/master/AsyncGuidance.md
- Channels: https://learn.microsoft.com/dotnet/core/extensions/channels
- Stephen Cleary's blog on async: https://blog.stephencleary.com/
