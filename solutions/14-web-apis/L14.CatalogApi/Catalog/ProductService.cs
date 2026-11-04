using System.Collections.Concurrent;
using L14.CatalogApi.Errors;

namespace L14.CatalogApi.Catalog;

// The internal model. It never leaves the API directly; endpoints map it to DTOs.
public sealed class Product
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Name { get; set; }
    public decimal Price { get; set; }
    public required string Sku { get; init; }
    public List<string> Tags { get; init; } = [];
    public string Currency { get; init; } = "USD";
}

public static class ProductMappings
{
    public static ProductDto ToDto(this Product p) => new(p.Id, p.Name, p.Price, p.Sku, p.Tags);
    public static ProductDtoV2 ToDtoV2(this Product p) => new(p.Id, p.Name, new MoneyDto(p.Price, p.Currency), p.Sku, p.Tags);
}

public interface IProductService
{
    Task<PagedResult<ProductDto>> ListAsync(ProductQuery query, CancellationToken ct);
    Task<Product?> FindAsync(Guid id, CancellationToken ct);
    Task<Product> GetAsync(Guid id, CancellationToken ct);            // throws NotFoundException
    Task<bool> SkuExistsAsync(string sku, CancellationToken ct);
    Task<Product> CreateAsync(CreateProductRequest request, CancellationToken ct);
    Task UpdateAsync(Guid id, UpdateProductRequest request, CancellationToken ct);
    Task DeleteAsync(Guid id, CancellationToken ct);
}

// In memory for this lesson. Lesson 15 replaces this kind of store with EF Core.
public sealed class InMemoryProductService : IProductService
{
    private readonly ConcurrentDictionary<Guid, Product> _products = new();

    public Task<PagedResult<ProductDto>> ListAsync(ProductQuery query, CancellationToken ct)
    {
        var pageSize = Math.Clamp(query.PageSize, 1, 100);   // cap the page size
        var page = Math.Max(query.Page, 1);
        var filtered = _products.Values
            .Where(p => query.Search is null || p.Name.Contains(query.Search, StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var items = filtered.Skip((page - 1) * pageSize).Take(pageSize).Select(p => p.ToDto()).ToList();
        return Task.FromResult(new PagedResult<ProductDto>(items, page, pageSize, filtered.Count));
    }

    public Task<Product?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult(_products.GetValueOrDefault(id));

    public async Task<Product> GetAsync(Guid id, CancellationToken ct) =>
        await FindAsync(id, ct) ?? throw new NotFoundException($"Product {id} was not found");

    public Task<bool> SkuExistsAsync(string sku, CancellationToken ct) =>
        Task.FromResult(_products.Values.Any(p => p.Sku.Equals(sku, StringComparison.OrdinalIgnoreCase)));

    public async Task<Product> CreateAsync(CreateProductRequest request, CancellationToken ct)
    {
        if (await SkuExistsAsync(request.Sku, ct))
            throw new ConflictException($"SKU {request.Sku} already exists");

        var product = new Product { Name = request.Name, Price = request.Price, Sku = request.Sku, Tags = [.. request.Tags ?? []] };
        _products[product.Id] = product;
        return product;
    }

    public async Task UpdateAsync(Guid id, UpdateProductRequest request, CancellationToken ct)
    {
        var product = await GetAsync(id, ct);
        product.Name = request.Name;
        product.Price = request.Price;
    }

    public Task DeleteAsync(Guid id, CancellationToken ct) =>
        _products.TryRemove(id, out _)
            ? Task.CompletedTask
            : throw new NotFoundException($"Product {id} was not found");
}
