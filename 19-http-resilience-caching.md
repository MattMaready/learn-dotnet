# Lesson 19: HTTP Clients, Resilience, and Caching

**Goal:** Call other services reliably and efficiently. Use `IHttpClientFactory` and typed clients, add retries/timeouts/circuit breakers with `Microsoft.Extensions.Http.Resilience`, and cache data with `HybridCache` and Redis.

**Prerequisites:** Lesson 18 (or 17 if you skipped UI)
**Time:** about 4 hours

---

## 1. Calling HTTP APIs correctly

### The `HttpClient` trap

```csharp
// BAD: creating and disposing HttpClient per request exhausts sockets under load
using var client = new HttpClient();

// ALSO BAD: one static HttpClient forever never picks up DNS changes
private static readonly HttpClient s_client = new();
```

### Use `IHttpClientFactory`

The factory pools and recycles the underlying handlers, solving both problems, and integrates with DI, logging, and resilience.

**Typed clients** are the cleanest pattern:

```csharp
public sealed class InventoryClient(HttpClient http)
{
    public async Task<StockLevel?> GetStockAsync(string sku, CancellationToken ct) =>
        await http.GetFromJsonAsync<StockLevel>($"api/stock/{Uri.EscapeDataString(sku)}", ct);

    public async Task ReserveAsync(ReserveStock request, CancellationToken ct)
    {
        using var response = await http.PostAsJsonAsync("api/reservations", request, ct);
        if (response.StatusCode == HttpStatusCode.Conflict)
            throw new InsufficientStockException(request.Sku, request.Quantity, 0);
        response.EnsureSuccessStatusCode();
    }
}

public sealed record StockLevel(string Sku, int Available);
public sealed record ReserveStock(string Sku, int Quantity, Guid OrderId);

builder.Services.AddHttpClient<InventoryClient>(c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Services:Inventory"]!);
    c.DefaultRequestHeaders.UserAgent.ParseAdd("Contoso.Orders/1.0");
});
```

Inject `InventoryClient` anywhere. Notice the business-facing methods hide HTTP details from callers.

### Delegating handlers

Cross-cutting concerns for outgoing calls (auth tokens, correlation headers) go in a `DelegatingHandler`, the outgoing equivalent of middleware:

```csharp
public sealed class CorrelationHandler(IHttpContextAccessor accessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (accessor.HttpContext?.Request.Headers["X-Correlation-Id"] is { Count: > 0 } id)
            request.Headers.TryAddWithoutValidation("X-Correlation-Id", id.ToString());
        return base.SendAsync(request, ct);
    }
}

builder.Services.AddTransient<CorrelationHandler>();
builder.Services.AddHttpClient<InventoryClient>(...).AddHttpMessageHandler<CorrelationHandler>();
```

(OpenTelemetry propagates trace context automatically, Lesson 21, so you often don't need a correlation handler.)

### Other options

- **Refit**: declare an interface, get a generated client.
- **Kiota / NSwag**: generate clients from an OpenAPI document (Lesson 14).
- **gRPC** (`Grpc.AspNetCore`, `Grpc.Net.ClientFactory`): high-performance, contract-first RPC between internal services, using Protocol Buffers and HTTP/2.

---

## 2. Resilience

In distributed systems, things fail transiently all the time: timeouts, 503s, dropped connections. Resilience strategies handle this gracefully.

| Strategy | What it does |
|---|---|
| **Timeout** | Give up after N seconds instead of hanging |
| **Retry** | Try again with exponential backoff + jitter, for transient failures only |
| **Circuit breaker** | After repeated failures, stop calling for a while ("fail fast") so the dependency can recover |
| **Rate limiter / bulkhead** | Limit concurrent calls to protect yourself and the dependency |
| **Hedging** | Send a second request if the first is slow; take whichever returns first |
| **Fallback** | Return a default/cached value when all else fails |

.NET uses **Polly v8** under the hood via `Microsoft.Extensions.Http.Resilience`:

```powershell
dotnet add package Microsoft.Extensions.Http.Resilience
```

```csharp
builder.Services.AddHttpClient<InventoryClient>(c => c.BaseAddress = new(...))
    .AddStandardResilienceHandler();
```

That one line adds a sensible pipeline: total timeout → retry (exponential backoff with jitter) → circuit breaker → per-attempt timeout, plus a rate limiter. Tune it:

```csharp
.AddStandardResilienceHandler(o =>
{
    o.Retry.MaxRetryAttempts = 4;
    o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(2);
    o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(10);
    o.CircuitBreaker.FailureRatio = 0.2;
    o.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(15);
});
```

### Rules for retries

- Retry only **transient** failures (network errors, 408, 429, 5xx). Never retry 400/401/403/404.
- Retry only **idempotent** operations, or make them idempotent with idempotency keys (Lesson 14). Retrying a non-idempotent `POST /payments` can charge a customer twice.
- Respect `Retry-After` headers (the standard handler does).
- Always set timeouts. The default `HttpClient.Timeout` is 100 seconds, far too long for most service calls.

### Resilience for non-HTTP code

Use a Polly pipeline directly for anything else (database calls, SDKs, message brokers):

```csharp
builder.Services.AddResiliencePipeline("blob-upload", p => p
    .AddRetry(new RetryStrategyOptions { MaxRetryAttempts = 3, BackoffType = DelayBackoffType.Exponential, UseJitter = true })
    .AddTimeout(TimeSpan.FromSeconds(30)));

public sealed class Uploader(ResiliencePipelineProvider<string> pipelines, BlobClient blob)
{
    private readonly ResiliencePipeline pipeline = pipelines.GetPipeline("blob-upload");

    public Task UploadAsync(Stream s, CancellationToken ct) =>
        pipeline.ExecuteAsync(async token => await blob.UploadAsync(s, overwrite: true, token), ct).AsTask();
}
```

---

## 3. Caching

Caching avoids repeated expensive work. Each layer has trade-offs.

| Cache | Where | Shared across instances? | Use for |
|---|---|---|---|
| `IMemoryCache` | In-process memory | No | Small, hot, per-instance data |
| `IDistributedCache` (Redis, SQL Server) | External | Yes | Data shared by many app instances |
| **`HybridCache`** | Both: L1 memory + L2 distributed | Yes | **The default choice in .NET 9+** |
| Output caching | Whole HTTP responses | Configurable | Cacheable GET endpoints (Lesson 24) |
| HTTP caching (`Cache-Control`, `ETag`) | Browser/CDN | n/a | Public, static, or rarely changing resources |

### `HybridCache`

```powershell
dotnet add package Microsoft.Extensions.Caching.Hybrid
dotnet add package Microsoft.Extensions.Caching.StackExchangeRedis   # optional L2
```

```csharp
builder.Services.AddStackExchangeRedisCache(o => o.Configuration = builder.Configuration.GetConnectionString("Redis"));
builder.Services.AddHybridCache(o =>
{
    o.DefaultEntryOptions = new HybridCacheEntryOptions
    {
        Expiration = TimeSpan.FromMinutes(10),            // L2 lifetime
        LocalCacheExpiration = TimeSpan.FromMinutes(1),   // L1 lifetime
    };
});
```

```csharp
public sealed class ProductCatalog(HybridCache cache, CatalogDbContext db)
{
    public async Task<ProductDto?> GetAsync(Guid id, CancellationToken ct) =>
        await cache.GetOrCreateAsync(
            $"product:{id}",
            async token => await db.Products
                .Where(p => p.Id == id)
                .Select(p => new ProductDto(p.Id, p.Name, p.Price))
                .SingleOrDefaultAsync(token),
            tags: ["products"],
            cancellationToken: ct);

    public async Task UpdatePriceAsync(Guid id, decimal price, CancellationToken ct)
    {
        await db.Products.Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Price, price), ct);
        await cache.RemoveAsync($"product:{id}", ct);       // invalidate
    }

    public ValueTask InvalidateAllAsync(CancellationToken ct) => cache.RemoveByTagAsync("products", ct);
}
```

`HybridCache` also prevents **cache stampede**: if 1,000 requests miss the same key at once, only one runs the factory; the rest wait for its result.

### Caching guidance

- **Cache invalidation is the hard part.** Prefer short expirations plus explicit invalidation on writes.
- **Key design**: include everything the value depends on: `product:{id}:{culture}:{tenant}`.
- **Never cache per-user/sensitive data under a shared key.** Include tenant/user in keys where relevant.
- **Measure hit rate** (Lesson 21). A cache with a 5% hit rate is just overhead.
- Cache **DTOs**, not EF entities (tracked entities and lazy proxies don't serialize well).

---

## 4. Putting it together: a resilient, cached dependency

```csharp
public sealed class PricingService(ExchangeRateClient rates, HybridCache cache, ILogger<PricingService> logger)
{
    public async Task<decimal> ConvertAsync(decimal amount, string from, string to, CancellationToken ct)
    {
        if (from == to) return amount;
        try
        {
            var rate = await cache.GetOrCreateAsync($"fx:{from}:{to}",
                async t => await rates.GetRateAsync(from, to, t),
                new HybridCacheEntryOptions { Expiration = TimeSpan.FromMinutes(15) },
                cancellationToken: ct);
            return Math.Round(amount * rate, 2);
        }
        catch (BrokenCircuitException ex)
        {
            logger.LogWarning(ex, "FX service unavailable; conversion {From}->{To} failed", from, to);
            throw new ServiceUnavailableException("Currency conversion is temporarily unavailable");
        }
    }
}
```

> **Coming from Java:** `IHttpClientFactory` + typed clients ≈ Spring `WebClient`/`RestClient` beans or Feign; Polly ≈ Resilience4j; `HybridCache` ≈ Caffeine + Redis via Spring Cache abstraction.
>
> **Coming from Node:** typed clients ≈ an axios instance per service; Polly ≈ cockatiel/opossum.

---

## Exercises

> **Worked solutions:** [solutions/19-resilience](solutions/19-resilience/README.md). Try each exercise yourself before you look.

1. **Flaky dependency:** Create a tiny "inventory" Minimal API that randomly returns 503 30% of the time and sometimes delays 5 seconds. Call it from your order API through a typed client with `AddStandardResilienceHandler`. Log retry attempts (enable `Polly` logging category) and observe the circuit opening.
2. **Test resilience:** Write a test using a fake `HttpMessageHandler` that fails twice then succeeds. Assert the client returns successfully and the handler was called 3 times.
3. **Cache it:** Add `HybridCache` with Redis (`docker run -p 6379:6379 -d redis:7`) to the product catalog. Measure response times before and after. Implement invalidation on update and prove that stale data isn't served.
4. **Stampede:** Fire 200 concurrent requests for the same uncached product and count how many database queries run with `IMemoryCache` (naive `TryGetValue`/`Set`) versus `HybridCache`.
5. **gRPC (optional):** Expose the inventory service via gRPC instead of HTTP/JSON and call it with a generated client.

## Check yourself

1. Why shouldn't you `new HttpClient()` per request? What does `IHttpClientFactory` fix?
2. Which failures should you retry, and why must retried operations be idempotent?
3. What does a circuit breaker protect, and what happens when it's open?
4. What is a cache stampede and how does `HybridCache` prevent it?
5. What should go into a cache key for a multi-tenant app?

## Further reading

- `IHttpClientFactory`: https://learn.microsoft.com/dotnet/core/extensions/httpclient-factory
- Build resilient HTTP apps: https://learn.microsoft.com/dotnet/core/resilience/http-resilience
- Polly: https://www.pollydocs.org/
- HybridCache: https://learn.microsoft.com/aspnet/core/performance/caching/hybrid
