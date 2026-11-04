using System.Diagnostics;
using L19.OrdersApi;
using Microsoft.Extensions.Caching.Hybrid;
using Polly.CircuitBreaker;
using Polly.Timeout;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddInventoryClient(new Uri(builder.Configuration["Services:Inventory"] ?? "http://localhost:5119/"));

// Exercise 3: HybridCache. If a Redis connection string is configured it becomes the shared L2 cache;
// otherwise HybridCache runs in-memory only. Try: docker run -p 6379:6379 -d redis:7
if (builder.Configuration.GetConnectionString("Redis") is { Length: > 0 } redis)
{
    builder.Services.AddStackExchangeRedisCache(o => o.Configuration = redis);
}
builder.Services.AddHybridCache(o => o.DefaultEntryOptions = new HybridCacheEntryOptions
{
    Expiration = TimeSpan.FromMinutes(10),
    LocalCacheExpiration = TimeSpan.FromMinutes(1),
});
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ProductDatabase>();
builder.Services.AddSingleton<ProductCatalog>();
builder.Services.AddSingleton<NaiveProductCatalog>();

var app = builder.Build();

app.UseExceptionHandler();

// --- Exercise 1: call the flaky service through the resilient client ---
app.MapGet("/stock/{sku}", async (string sku, InventoryClient inventory, CancellationToken ct) =>
{
    try
    {
        return Results.Ok(await inventory.GetStockAsync(sku, ct));
    }
    catch (BrokenCircuitException)
    {
        return Results.Problem("Inventory is unavailable right now (circuit open). Try again shortly.", statusCode: 503);
    }
    catch (Exception ex) when (ex is HttpRequestException or TimeoutRejectedException)
    {
        return Results.Problem("Inventory did not respond after several attempts.", statusCode: 503);
    }
});

// --- Exercise 3: cached product reads with invalidation ---
var seeded = app.Services.GetRequiredService<ProductDatabase>().Add("Trail Tent", 199m);
app.MapGet("/products/{id:guid}", async (Guid id, ProductCatalog catalog, CancellationToken ct) =>
{
    var sw = Stopwatch.StartNew();
    var product = await catalog.GetAsync(id, ct);
    return product is null ? Results.NotFound() : Results.Ok(new { product, elapsedMs = sw.ElapsedMilliseconds });
});
app.MapPut("/products/{id:guid}/price", async (Guid id, decimal price, ProductCatalog catalog, CancellationToken ct) =>
{
    await catalog.UpdatePriceAsync(id, price, ct);
    return Results.NoContent();
});
app.MapGet("/products/sample-id", () => seeded.Id);

app.Run();

public partial class Program;
