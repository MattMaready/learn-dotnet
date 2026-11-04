# Lesson 24: Performance and Scalability

**Goal:** Find and fix performance problems with evidence instead of guesses. Benchmark with BenchmarkDotNet, profile with Visual Studio, and use ASP.NET Core's scalability features: output caching, rate limiting, response compression, and AOT.

**Prerequisites:** Lesson 23
**Time:** about 4 hours

---

## 1. The performance workflow

1. **Define the goal** in numbers ("p95 of `GET /orders` under 150 ms at 500 req/s").
2. **Measure** under realistic load (k6, NBomber, Azure Load Testing) with production-like data volumes.
3. **Find the bottleneck** with a profiler, traces (Lesson 21), and database query plans. In business apps it's usually the database, then external calls, then allocations, then CPU.
4. **Fix the biggest bottleneck**, re-measure, repeat. Stop when you hit the goal.

Most real-world wins come from: fixing N+1 queries, adding the right index, projecting instead of loading full entities, caching, and removing unnecessary sequential `await`s. Micro-optimizations come last.

---

## 2. Benchmarking with BenchmarkDotNet

Never benchmark with a `Stopwatch` in a loop; JIT tiering, GC, and CPU effects make results misleading. BenchmarkDotNet handles warm-up, statistics, and memory diagnostics.

```powershell
dotnet new console -n Contoso.Benchmarks
dotnet add Contoso.Benchmarks package BenchmarkDotNet
```

```csharp
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;

BenchmarkRunner.Run<ParsingBenchmarks>();

[MemoryDiagnoser]
public class ParsingBenchmarks
{
    private const string Line = "2026-01-15T10:00:00Z|INFO|OrderService|Order 123 created";

    [Benchmark(Baseline = true)]
    public string SplitLevel() => Line.Split('|')[1];

    [Benchmark]
    public string SpanLevel()
    {
        var span = Line.AsSpan();
        var first = span.IndexOf('|');
        var rest = span[(first + 1)..];
        return rest[..rest.IndexOf('|')].ToString();
    }
}
```

Run in **Release**: `dotnet run -c Release`. Output includes mean time, error, allocations per operation, and GC counts. Use `[Params]` to test different input sizes, and multiple `[SimpleJob(RuntimeMoniker...)]` attributes to compare .NET versions side by side.

---

## 3. Profiling in Visual Studio

**Debug > Performance Profiler** (`Alt+F2`). Run against a **Release** build.

| Tool | Finds |
|---|---|
| **CPU Usage** | Hot methods (flame graph / call tree) |
| **.NET Object Allocation Tracking** | What allocates the most, and from where |
| **Memory Usage** | Heap snapshots and diffs for leaks |
| **.NET Async** | Slow or blocked async operations |
| **Database** | Every SQL query EF Core ran, with duration |
| **.NET Counters** | GC, thread pool, exceptions over time |

Also useful: the **Diagnostic Tools** window while debugging, **PerfView** for deep GC/CPU analysis, `dotnet-trace` + `dotnet-counters` in production-like environments, and continuous profilers in cloud APMs.

---

## 4. Common ASP.NET Core performance issues

| Symptom | Likely cause | Fix |
|---|---|---|
| Throughput collapses under load, threads climb | **Thread pool starvation** from sync-over-async (`.Result`, `.Wait()`) | Async all the way (Lesson 08) |
| Slow endpoint with many SQL statements | N+1 queries | Projection, `Include`, batching |
| Slow single query | Missing index, non-sargable `WHERE`, huge result | Index, rewrite query, paging |
| High memory, frequent Gen 2 GCs | Large allocations, caching too much, LOH churn | Pool buffers, stream instead of buffering, bound caches |
| Slow serialization of big payloads | Returning huge lists | Page, stream with `IAsyncEnumerable<T>`, compress |
| Latency spikes on cold start | JIT, first-request initialization | ReadyToRun/AOT, warm-up, compiled EF model |
| Slow calls to other services | Sequential awaits, no timeouts | `Task.WhenAll`, resilience timeouts, caching |

Check for thread pool starvation with `dotnet-counters`: a growing **ThreadPool Queue Length** and **Thread Count** under load is the classic sign.

---

## 5. Output caching

Cache whole responses on the server. Unlike HTTP response caching, the **server** controls it, and you can invalidate by tag.

```csharp
builder.Services.AddOutputCache(o =>
{
    o.AddBasePolicy(p => p.Expire(TimeSpan.FromSeconds(30)));
    o.AddPolicy("products", p => p.Expire(TimeSpan.FromMinutes(5)).SetVaryByQuery("page", "category").Tag("products"));
});
// For multiple instances, store in Redis:
// builder.Services.AddStackExchangeRedisOutputCache(o => o.Configuration = redisCs);

app.UseOutputCache();

app.MapGet("/products", ListProducts).CacheOutput("products");

app.MapPut("/products/{id}", async (Guid id, UpdateProduct body, IOutputCacheStore cache, CancellationToken ct) =>
{
    // ... update ...
    await cache.EvictByTagAsync("products", ct);
    return TypedResults.NoContent();
});
```

By default, output caching **does not cache** authenticated requests or responses that set cookies, which protects you from leaking one user's data to another. Only change that if you vary the cache by user.

---

## 6. Rate limiting

Protect your service and its dependencies from overload and abuse:

```csharp
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Per-user (or per-IP) fixed window
    o.AddPolicy("per-user", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.User.FindFirst("sub")?.Value
                          ?? httpContext.Connection.RemoteIpAddress?.ToString() ?? "anon",
            factory: _ => new FixedWindowRateLimiterOptions { PermitLimit = 100, Window = TimeSpan.FromMinutes(1) }));

    // Strict limit for login to slow brute force
    o.AddFixedWindowLimiter("login", l => { l.PermitLimit = 5; l.Window = TimeSpan.FromMinutes(1); });

    // Concurrency limit for an expensive report
    o.AddConcurrencyLimiter("reports", l => { l.PermitLimit = 2; l.QueueLimit = 10; });
});

app.UseRateLimiter();

app.MapGroup("/api").RequireRateLimiting("per-user");
app.MapPost("/account/login", ...).RequireRateLimiting("login");
app.MapGet("/reports/annual", ...).RequireRateLimiting("reports");
```

Algorithms: fixed window, sliding window, token bucket, concurrency. Note these limits are **per instance**; for global limits across many instances, enforce at the API gateway (Azure API Management, YARP, Kong) or use a Redis-backed limiter.

---

## 7. Other ASP.NET Core performance features

```csharp
// Response compression (often better done at the reverse proxy/CDN)
builder.Services.AddResponseCompression(o => o.EnableForHttps = true);
app.UseResponseCompression();

// Request timeouts
builder.Services.AddRequestTimeouts(o => o.DefaultPolicy = new() { Timeout = TimeSpan.FromSeconds(10) });
app.UseRequestTimeouts();

// Streaming large results instead of buffering them
app.MapGet("/exports/orders", (OrdersDbContext db) =>
    db.Orders.AsNoTracking().Select(o => new OrderRow(o.Id, o.PlacedAt, o.Status)).AsAsyncEnumerable());

// Static assets: MapStaticAssets() compresses and fingerprints at build time (Lesson 13)
```

### Server GC and containers

ASP.NET Core uses Server GC. In containers with small memory limits, the runtime respects cgroup limits, and DATAS (default since .NET 9) keeps the heap small. If you need to, tune with `DOTNET_GCHeapHardLimitPercent` or `<ConcurrentGarbageCollection>`, but measure first.

---

## 8. Native AOT for services

Native AOT gives fast startup (tens of milliseconds) and low memory: great for serverless, scale-to-zero containers, and high-density hosting.

```powershell
dotnet new webapiaot -n Contoso.Pricing.Api
dotnet publish -c Release -r linux-x64
```

Requirements: Minimal APIs (not controllers), source-generated JSON (`JsonSerializerContext`), no runtime reflection-based libraries, and EF Core with a precompiled model (EF Core AOT support is still limited; check current docs). Fix all trim/AOT warnings; they indicate real runtime failures.

Use AOT where startup and memory matter. For long-running, throughput-oriented services, JIT with Dynamic PGO typically achieves equal or better **peak** throughput.

---

## 9. Scalability principles

- **Stateless services**: keep session/user state out of process memory (use Redis, the database, or tokens), so any instance can serve any request and you can scale horizontally.
- **Scale the database thoughtfully**: indexes and query tuning first, then read replicas for read-heavy workloads, caching, and only then partitioning/sharding.
- **Asynchronous processing**: queue work that doesn't need to finish within the request (Lesson 20).
- **Back-pressure**: bounded queues, rate limiters, and concurrency limits prevent cascading failure.
- **Timeouts everywhere**, so slow dependencies can't tie up all your resources.
- **Load test** before you need to: find the breaking point and what breaks first.

> **Coming from Java:** BenchmarkDotNet ≈ JMH; VS Profiler ≈ JFR + JDK Mission Control / async-profiler; Native AOT ≈ GraalVM native-image.
>
> **Coming from Node:** thread pool starvation is the .NET analogue of blocking the event loop, with the same cure: never block on I/O.

---

## Exercises

> **Worked solutions:** [solutions/24-performance](solutions/24-performance/README.md). Try each exercise yourself before you look.

1. **Benchmark:** Use BenchmarkDotNet to compare: `string.Split` vs span parsing; `List<T>.Contains` vs `HashSet<T>.Contains` vs `FrozenSet<T>.Contains` for 10, 1,000, and 100,000 items; LINQ `Where().Select().ToList()` vs a `foreach` loop. Record results and explain them.
2. **Load test:** Use k6 or NBomber to load-test `GET /orders` with 1 million orders in the database. Record p50/p95/p99 and throughput. Profile with the VS **Database** and **CPU** tools, apply two fixes (index, projection, caching), and re-measure.
3. **Starvation:** Add an endpoint that does `Task.Delay(500).Wait()`. Load it with 200 concurrent users and watch thread pool metrics with `dotnet-counters`. Fix it and compare.
4. **Output cache + rate limit:** Add output caching with tag invalidation to the product list and a per-user rate limit to the API. Write integration tests: second request is served from cache; 101st request in a minute returns 429.
5. **AOT service:** Build a small AOT pricing API with source-generated JSON. Compare startup time, memory, and image size with the JIT version in a container.

## Check yourself

1. Why is `Stopwatch` in a loop a bad benchmark?
2. What are the signs of thread pool starvation, and what usually causes it?
3. Why doesn't output caching cache authenticated requests by default?
4. Why are ASP.NET Core rate limits per instance, and what do you do about it?
5. When is Native AOT a good choice for a service, and when isn't it?

## Further reading

- ASP.NET Core performance best practices: https://learn.microsoft.com/aspnet/core/fundamentals/best-practices
- BenchmarkDotNet: https://benchmarkdotnet.org/
- Visual Studio profiling: https://learn.microsoft.com/visualstudio/profiling/
- Output caching: https://learn.microsoft.com/aspnet/core/performance/caching/output
- Rate limiting: https://learn.microsoft.com/aspnet/core/performance/rate-limit
