using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace L24.FastApi.Tests;

// Exercise 4: output caching and rate limiting, verified through HTTP.
public class FastApiTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static WebApplicationFactory<Program> CreateFactory(int permitsPerMinute = 100) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            b.UseSetting("RateLimit:PermitsPerMinute", permitsPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    private static HttpClient ClientFor(WebApplicationFactory<Program> factory, string user)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-User-Id", user);
        return client;
    }

    [Fact]
    public async Task SecondRequest_IsServedFromTheOutputCache()
    {
        await using var factory = CreateFactory();
        var store = factory.Services.GetRequiredService<ProductStore>();
        var client = ClientFor(factory, "alice");

        await client.GetStringAsync("/api/products?category=camping", Ct);
        await client.GetStringAsync("/api/products?category=camping", Ct);

        store.Reads.ShouldBe(1);
    }

    [Fact]
    public async Task DifferentQuery_IsCachedSeparately()
    {
        await using var factory = CreateFactory();
        var store = factory.Services.GetRequiredService<ProductStore>();
        var client = ClientFor(factory, "alice");

        await client.GetStringAsync("/api/products?category=camping", Ct);
        await client.GetStringAsync("/api/products?category=clothing", Ct);

        store.Reads.ShouldBe(2);   // SetVaryByQuery("category")
    }

    [Fact]
    public async Task UpdatingAPrice_EvictsTheCache()
    {
        await using var factory = CreateFactory();
        var client = ClientFor(factory, "alice");
        (await client.GetStringAsync("/api/products?category=camping", Ct)).ShouldContain("199");

        (await client.PutAsync("/api/products/1/price?price=149", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var after = await client.GetStringAsync("/api/products?category=camping", Ct);
        after.ShouldContain("149");
        after.ShouldNotContain("199");
    }

    [Fact]
    public async Task RateLimit_Returns429_PerUser()
    {
        await using var factory = CreateFactory(permitsPerMinute: 3);
        var alice = ClientFor(factory, "alice");
        var bob = ClientFor(factory, "bob");

        for (int i = 0; i < 3; i++)
            (await alice.GetAsync("/api/products", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await alice.GetAsync("/api/products", Ct)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await bob.GetAsync("/api/products", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);   // Bob has his own budget
    }
}
