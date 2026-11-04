# Lesson 14 solutions

Run with `dotnet run --project L14.CatalogApi` (or F5). In Development, Scalar's interactive docs open at `/scalar`, and [catalog.http](L14.CatalogApi/catalog.http) has ready-made requests.

| Exercise | Where |
|---|---|
| 1. Catalog API with controllers, then Minimal APIs | Controllers: [ProductsController.cs](L14.CatalogApi/Controllers/ProductsController.cs) at `/api/controllers/products`. Minimal APIs: [ProductEndpoints.cs](L14.CatalogApi/Catalog/ProductEndpoints.cs) at `/api/v1/products`. Same service and DTOs behind both, so you can compare them side by side. |
| 2. Exception handler and ProblemDetails | [DomainExceptionHandler.cs](L14.CatalogApi/Errors/DomainExceptionHandler.cs), configured in [Program.cs](L14.CatalogApi/Program.cs). A test checks that `/api/crash` hides its message in Production. |
| 3. FluentValidation with an async rule, as a reusable filter | [CreateProductValidator.cs](L14.CatalogApi/Validation/CreateProductValidator.cs) |
| 4. OpenAPI with a UI | `AddOpenApi` and `MapScalarApiReference` in [Program.cs](L14.CatalogApi/Program.cs). For the Kiota client, see below. |
| 5. Versioning: v2 returns price as an object | `GetByIdV1` / `GetByIdV2` in [ProductEndpoints.cs](L14.CatalogApi/Catalog/ProductEndpoints.cs) |

## Exercise 4: generate a client with Kiota

With the API running:

```powershell
dotnet tool install -g Microsoft.OpenApi.Kiota
kiota generate -l CSharp -d https://localhost:7014/openapi/v1.json -c CatalogClient -n Contoso.Catalog.Client -o ./CatalogClient
```

Add the generated folder to a console project, add the `Microsoft.Kiota.Bundle` package, and call the API with typed methods.

Tests: [CatalogApiTests.cs](L14.CatalogApi.Tests/CatalogApiTests.cs) run every check against both implementations where it makes sense.
