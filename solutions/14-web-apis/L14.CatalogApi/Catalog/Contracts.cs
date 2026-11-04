using System.ComponentModel.DataAnnotations;

namespace L14.CatalogApi.Catalog;

public sealed record CreateProductRequest(
    [Required, StringLength(100, MinimumLength = 2)] string Name,
    [Range(0.01, 1_000_000)] decimal Price,
    [Required, RegularExpression(@"^[A-Z]{3}-\d{4}$")] string Sku,
    [MaxLength(10)] string[]? Tags);

public sealed record UpdateProductRequest(
    [Required, StringLength(100, MinimumLength = 2)] string Name,
    [Range(0.01, 1_000_000)] decimal Price);

/// <summary>Version 1: price is a plain number.</summary>
public sealed record ProductDto(Guid Id, string Name, decimal Price, string Sku, IReadOnlyList<string> Tags);

/// <summary>Version 2: price is an object with a currency (a breaking change, so it needs a new version).</summary>
public sealed record ProductDtoV2(Guid Id, string Name, MoneyDto Price, string Sku, IReadOnlyList<string> Tags);

public sealed record MoneyDto(decimal Amount, string Currency);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public sealed record ProductQuery(int Page = 1, int PageSize = 20, string? Search = null);
