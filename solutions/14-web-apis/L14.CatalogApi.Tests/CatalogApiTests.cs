using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using L14.CatalogApi.Catalog;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;

namespace L14.CatalogApi.Tests;

public class CatalogApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static CreateProductRequest NewProduct(string? sku = null) =>
        new("Trail Tent", 199.99m, sku ?? $"TNT-{Random.Shared.Next(1000, 9999)}", ["camping"]);

    [Theory]
    [InlineData("/api/controllers/products")]
    [InlineData("/api/v1/products")]
    public async Task Create_ReturnsCreatedWithLocation(string url)
    {
        var response = await factory.CreateClient().PostAsJsonAsync(url, NewProduct(), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.Location.ShouldNotBeNull();
    }

    [Theory]
    [InlineData("/api/controllers/products")]
    [InlineData("/api/v1/products")]
    public async Task Create_Invalid_Returns400WithFieldErrors(string url)
    {
        var response = await factory.CreateClient().PostAsJsonAsync(url, new { name = "x", price = 0, sku = "bad" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Ct);
        problem!.Errors.Keys.ShouldContain(k => k.Equals("Sku", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Controller_DuplicateSku_Returns409ProblemDetailsWithTraceId()
    {
        var client = factory.CreateClient();
        var product = NewProduct();
        await client.PostAsJsonAsync("/api/controllers/products", product, Ct);

        var response = await client.PostAsJsonAsync("/api/controllers/products", product, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        problem!.Extensions.ShouldContainKey("traceId");
    }

    [Fact]
    public async Task Minimal_DuplicateSku_IsCaughtByFluentValidation()
    {
        var client = factory.CreateClient();
        var product = NewProduct();
        await client.PostAsJsonAsync("/api/v1/products", product, Ct);

        var response = await client.PostAsJsonAsync("/api/v1/products", product, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("SKU already exists");
    }

    [Fact]
    public async Task Delete_Missing_Returns404()
    {
        var response = await factory.CreateClient().DeleteAsync($"/api/v1/products/{Guid.NewGuid()}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Versioning_V1NumberAndV2Object()
    {
        var client = factory.CreateClient();
        var created = await (await client.PostAsJsonAsync("/api/v1/products", NewProduct(), Ct))
            .Content.ReadFromJsonAsync<ProductDto>(Ct);

        var v1 = await client.GetFromJsonAsync<JsonElement>($"/api/v1/products/{created!.Id}", Ct);
        var v2 = await client.GetFromJsonAsync<JsonElement>($"/api/v2/products/{created.Id}", Ct);

        v1.GetProperty("price").ValueKind.ShouldBe(JsonValueKind.Number);
        v2.GetProperty("price").GetProperty("currency").GetString().ShouldBe("USD");
    }

    [Fact]
    // With URL-segment versioning, an unknown version is just a URL that does not exist: 404.
    // (Header or query-string versioning return 400 "UnsupportedApiVersion" instead.)
    public async Task UnknownVersion_Returns404()
    {
        var response = await factory.CreateClient().GetAsync("/api/v3/products", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task UnexpectedError_InProduction_HidesDetails()
    {
        var production = factory.WithWebHostBuilder(b => b.UseEnvironment("Production"));

        var response = await production.CreateClient().GetAsync("/api/crash", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldNotContain("Secret internal detail");
    }

    [Fact]
    public async Task OpenApi_DocumentsNotFoundResponses()
    {
        var json = await factory.CreateClient().GetStringAsync("/openapi/v1.json", Ct);

        json.ShouldContain("\"404\"");
        json.ShouldContain("Contoso Catalog API");
    }
}
