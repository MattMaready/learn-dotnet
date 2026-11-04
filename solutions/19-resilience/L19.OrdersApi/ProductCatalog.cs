using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Caching.Memory;

namespace L19.OrdersApi;

public sealed record ProductDto(Guid Id, string Name, decimal Price);

// Stands in for a database. Counts reads so we can see what the cache saves, and is slow on purpose.
public sealed class ProductDatabase
{
    private readonly ConcurrentDictionary<Guid, ProductDto> _products = new();
    private int _reads;

    public int Reads => _reads;
    public TimeSpan Latency { get; set; } = TimeSpan.FromMilliseconds(100);

    public ProductDto Add(string name, decimal price)
    {
        var p = new ProductDto(Guid.NewGuid(), name, price);
        _products[p.Id] = p;
        return p;
    }

    public async Task<ProductDto?> GetAsync(Guid id, CancellationToken ct)
    {
        Interlocked.Increment(ref _reads);
        await Task.Delay(Latency, ct);
        return _products.GetValueOrDefault(id);
    }

    public void UpdatePrice(Guid id, decimal price) => _products[id] = _products[id] with { Price = price };
    public void ResetReads() => Interlocked.Exchange(ref _reads, 0);
}

// Exercise 3: HybridCache with invalidation on update.
public sealed class ProductCatalog(HybridCache cache, ProductDatabase db)
{
    private static string Key(Guid id) => $"product:{id}";

    public async Task<ProductDto?> GetAsync(Guid id, CancellationToken ct) =>
        await cache.GetOrCreateAsync(Key(id),
            async token => await db.GetAsync(id, token),
            tags: ["products"],
            cancellationToken: ct);

    public async Task UpdatePriceAsync(Guid id, decimal price, CancellationToken ct)
    {
        db.UpdatePrice(id, price);
        await cache.RemoveAsync(Key(id), ct);   // invalidate, so the next read sees the new price
    }

    public ValueTask InvalidateAllAsync(CancellationToken ct) => cache.RemoveByTagAsync("products", ct);
}

// Exercise 4: the naive pattern. When 200 requests miss at once, all 200 hit the database (a stampede).
public sealed class NaiveProductCatalog(IMemoryCache cache, ProductDatabase db)
{
    public async Task<ProductDto?> GetAsync(Guid id, CancellationToken ct)
    {
        var key = $"naive:{id}";
        if (cache.TryGetValue(key, out ProductDto? cached)) return cached;
        var value = await db.GetAsync(id, ct);
        cache.Set(key, value, TimeSpan.FromMinutes(5));
        return value;
    }
}
