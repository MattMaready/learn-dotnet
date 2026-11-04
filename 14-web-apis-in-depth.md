# Lesson 14: Web APIs in Depth: Controllers, Validation, OpenAPI, and Errors

**Goal:** Build production-quality HTTP APIs: choose between controllers and Minimal APIs, validate input, return consistent errors with ProblemDetails, document with OpenAPI, and version your API.

**Prerequisites:** Lesson 13
**Time:** about 4 hours

---

## 1. Controllers

Controllers are the original (and still fully supported) way to build APIs in ASP.NET Core. Many existing enterprise codebases use them.

```csharp
builder.Services.AddControllers();
// ...
app.MapControllers();
```

```csharp
[ApiController]
[Route("api/[controller]")]                // -> api/products
[Produces("application/json")]
public sealed class ProductsController(IProductService products) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<ProductDto>>> List(
        [FromQuery] ProductQuery query, CancellationToken ct) =>
        Ok(await products.ListAsync(query, ct));

    [HttpGet("{id:guid}", Name = nameof(GetById))]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDto>> GetById(Guid id, CancellationToken ct) =>
        await products.FindAsync(id, ct) is { } p ? Ok(p) : NotFound();

    [HttpPost]
    [ProducesResponseType<ProductDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ProductDto>> Create(CreateProductRequest request, CancellationToken ct)
    {
        var created = await products.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }
}
```

`[ApiController]` enables:
- Automatic `400` responses with `ValidationProblemDetails` when model validation fails.
- Binding source inference (`[FromBody]` for complex types, etc.).
- `ProblemDetails` for error status codes.

### Controllers vs. Minimal APIs

| | Minimal APIs | Controllers |
|---|---|---|
| Performance | Slightly faster, less allocation | Fast |
| Native AOT | Supported | Not supported |
| Organization | Route groups + static classes (you choose the structure) | Convention-based classes |
| Filters | Endpoint filters | Rich action/result/exception filter pipeline |
| Microsoft's direction | Recommended for new APIs | Fully supported, mature |

**Recommendation:** use Minimal APIs for new services; be fluent in controllers because you will maintain them. The concepts below apply to both.

---

## 2. Input validation

Never trust input. Validate at the API boundary, then enforce business invariants in the domain (Lesson 22).

### Data annotations

```csharp
public sealed record CreateProductRequest(
    [Required, StringLength(100, MinimumLength = 2)] string Name,
    [Range(0.01, 1_000_000)] decimal Price,
    [Required, RegularExpression("^[A-Z]{3}-\\d{4}$")] string Sku,
    [MaxLength(10)] string[]? Tags);
```

- **Controllers** with `[ApiController]` validate automatically.
- **Minimal APIs** in .NET 10: call `builder.Services.AddValidation();` and annotated parameters/records are validated automatically, returning `400` with `ValidationProblemDetails`.

Custom attributes, or `IValidatableObject` for cross-field rules:

```csharp
public sealed record DateRange(DateOnly From, DateOnly To) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (To < From)
            yield return new ValidationResult("'To' must be on or after 'From'", [nameof(To)]);
    }
}
```

### FluentValidation

Many enterprise teams prefer **FluentValidation** for complex, testable rules kept outside the DTO:

```csharp
public sealed class CreateProductValidator : AbstractValidator<CreateProductRequest>
{
    public CreateProductValidator(IProductRepository repo)
    {
        RuleFor(x => x.Name).NotEmpty().Length(2, 100);
        RuleFor(x => x.Price).GreaterThan(0);
        RuleFor(x => x.Sku).Matches("^[A-Z]{3}-\\d{4}$")
            .MustAsync(async (sku, ct) => !await repo.SkuExistsAsync(sku, ct))
            .WithMessage("SKU already exists");
    }
}
```

Run it from an endpoint filter (Minimal APIs) or an action filter (controllers) and return `TypedResults.ValidationProblem(result.ToDictionary())`.

---

## 3. Consistent errors with ProblemDetails (RFC 9457)

Every error response should have the same shape so clients can handle errors uniformly:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.5",
  "title": "Not Found",
  "status": 404,
  "detail": "Product 3fa85f64... was not found",
  "instance": "/api/products/3fa85f64...",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01"
}
```

Enable it:

```csharp
builder.Services.AddProblemDetails(o =>
{
    o.CustomizeProblemDetails = ctx =>
        ctx.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;
});

app.UseExceptionHandler();     // unhandled exceptions -> 500 ProblemDetails
app.UseStatusCodePages();      // bare 404/405 etc. -> ProblemDetails
```

### Global exception handling with `IExceptionHandler`

Map known exception types to proper status codes in one place:

```csharp
public sealed class DomainExceptionHandler(IProblemDetailsService problems, ILogger<DomainExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
            ConflictException => (StatusCodes.Status409Conflict, "Conflict"),
            DomainException => (StatusCodes.Status422UnprocessableEntity, "Business rule violated"),
            _ => (0, null)
        };

        if (status == 0) return false;   // let the default handler produce a 500

        logger.LogWarning(exception, "Handled domain exception");
        http.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = exception,
            ProblemDetails = { Title = title, Detail = exception.Message, Status = status }
        });
    }
}

builder.Services.AddExceptionHandler<DomainExceptionHandler>();
```

**Security:** never leak stack traces or internal messages for 500 errors in production. The default handler only shows details in Development.

### Mapping `Result` to HTTP

If you use the Result pattern (Lesson 06), write one mapping function:

```csharp
public static class ResultHttpExtensions
{
    public static IResult ToProblem(this Error error) => error.Code switch
    {
        var c when c.EndsWith(".not_found") => TypedResults.Problem(error.Message, statusCode: 404),
        var c when c.EndsWith(".conflict") => TypedResults.Problem(error.Message, statusCode: 409),
        var c when c.StartsWith("validation.") => TypedResults.Problem(error.Message, statusCode: 400),
        _ => TypedResults.Problem(error.Message, statusCode: 422)
    };
}
```

---

## 4. OpenAPI documentation

.NET 9+ includes **built-in OpenAPI document generation** (`Microsoft.AspNetCore.OpenApi`); .NET 10 generates **OpenAPI 3.1** by default.

```csharp
builder.Services.AddOpenApi(o =>
{
    o.AddDocumentTransformer((doc, ctx, ct) =>
    {
        doc.Info.Title = "Contoso Catalog API";
        doc.Info.Version = "v1";
        return Task.CompletedTask;
    });
});

app.MapOpenApi();    // /openapi/v1.json
```

Enrich endpoints:

```csharp
group.MapGet("/{id:guid}", GetById)
    .WithName("GetProduct")
    .WithSummary("Get a product by id")
    .WithDescription("Returns 404 if the product does not exist.");
```

XML doc comments (`/// <summary>`) are also picked up when `<GenerateDocumentationFile>true</GenerateDocumentationFile>` is on.

The built-in package generates the document but has no UI. Add one:
- **Scalar**: `app.MapScalarApiReference();` (package `Scalar.AspNetCore`)
- **Swagger UI**: `app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "v1"));` (package `Swashbuckle.AspNetCore.SwaggerUI`)

Generate typed clients from the document with **Kiota** or **NSwag**, or produce the document at build time with `Microsoft.Extensions.ApiDescription.Server` for CI checks.

---

## 5. API design guidelines

- **Resources are nouns, plural**: `/orders`, `/orders/{id}`, `/orders/{id}/lines`.
- **Use HTTP methods correctly**: GET (safe), PUT (replace, idempotent), PATCH (partial update), POST (create / non-idempotent action), DELETE (idempotent).
- **Status codes**: 200 OK, 201 Created (+ `Location` header), 204 No Content, 400 Bad Request (malformed/invalid), 401 Unauthorized (not authenticated), 403 Forbidden (not allowed), 404 Not Found, 409 Conflict, 412 Precondition Failed (concurrency), 422 Unprocessable (business rule), 429 Too Many Requests, 500 server error.
- **Never expose your database entities directly.** Map to request/response DTOs. Prevents over-posting attacks and decouples your API contract from your schema.
- **Paging** for every list: `?page=2&pageSize=50` or cursor-based (`?after=...`) for large or fast-changing data. Cap the max page size.
- **Idempotency keys** for POSTs that create payments/orders: clients send `Idempotency-Key`, the server stores and replays the result for retries.
- **Concurrency**: return an `ETag`, require `If-Match` on updates, return `412` on mismatch (Lesson 16).
- **Long-running operations**: return `202 Accepted` with a status URL.

### Mapping between entities and DTOs

Hand-written mapping is clear and fast:

```csharp
public static class ProductMappings
{
    public static ProductDto ToDto(this Product p) => new(p.Id, p.Name, p.Price, p.Sku);
}
```

Source-generated mappers like **Mapperly** remove the boilerplate with no runtime reflection. (AutoMapper is widespread in older code and now requires a commercial license for many uses.)

---

## 6. API versioning

Use the `Asp.Versioning.Http` (Minimal APIs) or `Asp.Versioning.Mvc` (controllers) packages.

```csharp
builder.Services.AddApiVersioning(o =>
{
    o.DefaultApiVersion = new ApiVersion(1);
    o.ReportApiVersions = true;
    o.ApiVersionReader = new UrlSegmentApiVersionReader();
});

var versions = app.NewApiVersionSet().HasApiVersion(new(1)).HasApiVersion(new(2)).Build();

var v1 = app.MapGroup("/api/v{version:apiVersion}/products").WithApiVersionSet(versions).MapToApiVersion(1);
var v2 = app.MapGroup("/api/v{version:apiVersion}/products").WithApiVersionSet(versions).MapToApiVersion(2);
```

Strategies: URL segment (`/v2/`), query string (`?api-version=2`), header, or media type. URL segment is the most explicit and easiest for consumers. Only bump the major version for **breaking** changes; additive changes don't need a new version.

---

## 7. Other things production APIs need (covered later)

| Concern | Lesson |
|---|---|
| Authentication and authorization | 17 |
| Rate limiting, output caching, response compression | 24 |
| Health checks, tracing, metrics | 21 |
| Resilience for outgoing calls | 19 |
| Integration tests | 23 |

> **Coming from Spring:** `[ApiController]` ≈ `@RestController`, `ActionResult<T>` ≈ `ResponseEntity<T>`, `IExceptionHandler` ≈ `@ControllerAdvice`, ProblemDetails is supported by Spring 6 too.
>
> **Coming from Express/NestJS:** controllers ≈ NestJS controllers, filters ≈ interceptors/exception filters, data annotations ≈ class-validator.

---

## Exercises

> **Worked solutions:** [solutions/14-web-apis](solutions/14-web-apis/README.md). Try each exercise yourself before you look.

1. **Catalog API (controllers):** Build a `ProductsController` with full CRUD over an in-memory store, data annotation validation, `CreatedAtAction`, and `ProducesResponseType` attributes. Then re-implement the same API with Minimal APIs and compare the two versions.
2. **Errors:** Implement `DomainExceptionHandler`. Throw `NotFoundException` from a service and verify the client gets a 404 ProblemDetails with a `traceId`. Throw an `InvalidOperationException` and confirm a generic 500 with no stack trace when `ASPNETCORE_ENVIRONMENT=Production`.
3. **FluentValidation:** Add a validator with an async uniqueness rule and wire it into a reusable `ValidationFilter<T>` endpoint filter.
4. **OpenAPI:** Add Scalar or Swagger UI. Make sure every endpoint documents all its response types (no undocumented 404s). Generate a C# client with Kiota and call the API from a console app.
5. **Versioning:** Add `v2` of `GET /products/{id}` that returns price as an object `{ amount, currency }` while `v1` keeps returning a number.

## Check yourself

1. What does `[ApiController]` do for you?
2. What is ProblemDetails and why should every error use it?
3. Why shouldn't you return EF Core entities directly from an API?
4. Which status code would you return for: invalid JSON, a duplicate SKU, an order that can't be cancelled because it already shipped, and a stale update?
5. When do you need a new API version, and when don't you?

## Further reading

- Choose between controllers and Minimal APIs: https://learn.microsoft.com/aspnet/core/fundamentals/apis
- Handle errors in ASP.NET Core APIs: https://learn.microsoft.com/aspnet/core/fundamentals/error-handling-api
- OpenAPI in ASP.NET Core: https://learn.microsoft.com/aspnet/core/fundamentals/openapi/overview
- Microsoft REST API Guidelines: https://github.com/microsoft/api-guidelines
- API versioning: https://github.com/dotnet/aspnet-api-versioning
