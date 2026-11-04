using System.Threading.RateLimiting;
using Microsoft.AspNetCore.OutputCaching;

var builder = WebApplication.CreateBuilder(args);

// ---------- Exercise 4a: output caching with tag-based invalidation ----------
builder.Services.AddOutputCache(o =>
{
    o.AddPolicy("products", p => p.Expire(TimeSpan.FromMinutes(5)).SetVaryByQuery("category").Tag("products"));
});

// ---------- Exercise 4b: rate limiting per user (or per IP when anonymous) ----------
var permitsPerMinute = builder.Configuration.GetValue("RateLimit:PermitsPerMinute", 100);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("per-user", http => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: http.Request.Headers["X-User-Id"].FirstOrDefault()
                      ?? http.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
        factory: _ => new FixedWindowRateLimiterOptions { PermitLimit = permitsPerMinute, Window = TimeSpan.FromMinutes(1) }));
});

builder.Services.AddSingleton<ProductStore>();

var app = builder.Build();

app.UseRateLimiter();
app.UseOutputCache();

var api = app.MapGroup("/api").RequireRateLimiting("per-user");

api.MapGet("/products", (string? category, ProductStore store) => store.List(category))
    .CacheOutput("products");

api.MapPut("/products/{id:int}/price", async (int id, decimal price, ProductStore store, IOutputCacheStore cache, CancellationToken ct) =>
{
    store.SetPrice(id, price);
    await cache.EvictByTagAsync("products", ct);   // the next GET sees the new price
    return Results.NoContent();
});

// ---------- Exercise 3: thread pool starvation ----------
// BAD: blocks a thread pool thread for 500 ms. Under load, threads run out and everything stalls.
app.MapGet("/starve/blocking", () =>
{
    Task.Delay(500).Wait();
    return "done";
});

// GOOD: the thread is released while waiting.
app.MapGet("/starve/async", async () =>
{
    await Task.Delay(500);
    return "done";
});

app.Run();

public partial class Program;

public sealed record Product(int Id, string Name, string Category, decimal Price);

// Counts how often the "database" is actually hit, so tests can prove the cache works.
public sealed class ProductStore
{
    private readonly Dictionary<int, Product> _products = new()
    {
        [1] = new(1, "Trail Tent", "camping", 199m),
        [2] = new(2, "Camp Stove", "camping", 49m),
        [3] = new(3, "Rain Jacket", "clothing", 129m),
    };
    private int _reads;

    public int Reads => _reads;

    public IReadOnlyList<Product> List(string? category)
    {
        Interlocked.Increment(ref _reads);
        lock (_products)
            return [.. _products.Values.Where(p => category is null || p.Category == category)];
    }

    public void SetPrice(int id, decimal price)
    {
        lock (_products) _products[id] = _products[id] with { Price = price };
    }
}
