using L14.CatalogApi.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace L14.CatalogApi.Controllers;

/// <summary>Exercise 1, version A: the catalog API as a controller.</summary>
[ApiController]
[Route("api/controllers/products")]
[Produces("application/json")]
[Tags("Products (controllers)")]
public sealed class ProductsController(IProductService products) : ControllerBase
{
    /// <summary>Lists products, with paging and search.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<ProductDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ProductDto>>> List([FromQuery] ProductQuery query, CancellationToken ct) =>
        Ok(await products.ListAsync(query, ct));

    /// <summary>Gets one product.</summary>
    [HttpGet("{id:guid}", Name = "Controllers_GetProduct")]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDto>> GetById(Guid id, CancellationToken ct) =>
        await products.FindAsync(id, ct) is { } p ? Ok(p.ToDto()) : NotFound();

    /// <summary>Creates a product. [ApiController] validates the data annotations automatically.</summary>
    [HttpPost]
    [ProducesResponseType<ProductDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProductDto>> Create(CreateProductRequest request, CancellationToken ct)
    {
        var created = await products.CreateAsync(request, ct);   // ConflictException -> 409 via the exception handler
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created.ToDto());
    }

    /// <summary>Replaces a product's name and price.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, UpdateProductRequest request, CancellationToken ct)
    {
        await products.UpdateAsync(id, request, ct);
        return NoContent();
    }

    /// <summary>Deletes a product.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await products.DeleteAsync(id, ct);
        return NoContent();
    }
}
