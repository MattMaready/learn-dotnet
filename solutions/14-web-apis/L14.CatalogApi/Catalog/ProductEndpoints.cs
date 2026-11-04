using Asp.Versioning;
using Asp.Versioning.Builder;
using L14.CatalogApi.Validation;
using Microsoft.AspNetCore.Http.HttpResults;

namespace L14.CatalogApi.Catalog;

// Exercise 1, version B: the same API with Minimal APIs, plus versioning (exercise 5).
public static class ProductEndpoints
{
    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        ApiVersionSet versions = app.NewApiVersionSet()
            .HasApiVersion(new ApiVersion(1))
            .HasApiVersion(new ApiVersion(2))
            .ReportApiVersions()
            .Build();

        var group = app.MapGroup("/api/v{version:apiVersion}/products")
            .WithApiVersionSet(versions)
            .WithTags("Products (minimal)");

        // Endpoints that are the same in v1 and v2
        group.MapGet("/", List).HasApiVersion(1).HasApiVersion(2);
        group.MapPost("/", Create)
            .HasApiVersion(1).HasApiVersion(2)
            .AddEndpointFilter<ValidationFilter<CreateProductRequest>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);
        group.MapDelete("/{id:guid}", Delete).HasApiVersion(1).HasApiVersion(2)
            .ProducesProblem(StatusCodes.Status404NotFound);

        // GET by id differs: v1 returns a number for price, v2 returns { amount, currency }
        group.MapGet("/{id:guid}", GetByIdV1).MapToApiVersion(1)
            .WithName("GetProductV1")
            .WithSummary("Get a product by id (price as a number)");
        group.MapGet("/{id:guid}", GetByIdV2).MapToApiVersion(2)
            .WithName("GetProductV2")
            .WithSummary("Get a product by id (price with currency)");

        return app;
    }

    private static async Task<Ok<PagedResult<ProductDto>>> List(
        [AsParameters] ProductQuery query, IProductService products, CancellationToken ct) =>
        TypedResults.Ok(await products.ListAsync(query, ct));

    private static async Task<Results<Ok<ProductDto>, NotFound>> GetByIdV1(
        Guid id, IProductService products, CancellationToken ct) =>
        await products.FindAsync(id, ct) is { } p ? TypedResults.Ok(p.ToDto()) : TypedResults.NotFound();

    private static async Task<Results<Ok<ProductDtoV2>, NotFound>> GetByIdV2(
        Guid id, IProductService products, CancellationToken ct) =>
        await products.FindAsync(id, ct) is { } p ? TypedResults.Ok(p.ToDtoV2()) : TypedResults.NotFound();

    private static async Task<Created<ProductDto>> Create(
        CreateProductRequest request, IProductService products, HttpContext http, CancellationToken ct)
    {
        var created = await products.CreateAsync(request, ct);
        var version = http.GetRouteValue("version") ?? "1";   // from /api/v{version}/...
        return TypedResults.Created($"/api/v{version}/products/{created.Id}", created.ToDto());
    }

    private static async Task<NoContent> Delete(Guid id, IProductService products, CancellationToken ct)
    {
        await products.DeleteAsync(id, ct);   // NotFoundException -> 404 via the exception handler
        return TypedResults.NoContent();
    }
}
