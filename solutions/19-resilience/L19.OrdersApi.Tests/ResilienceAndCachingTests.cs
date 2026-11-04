using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;

namespace L19.OrdersApi.Tests;

// Exercise 2: test the resilience pipeline with a fake HttpMessageHandler.
public class ResilienceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class ScriptedHandler(params HttpStatusCode[] script) : HttpMessageHandler
    {
        public int Calls;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var status = script[Math.Min(Calls, script.Length - 1)];
            Interlocked.Increment(ref Calls);
            var response = new HttpResponseMessage(status);
            if (status == HttpStatusCode.OK) response.Content = JsonContent.Create(new StockLevel("SKU-1", 7));
            return Task.FromResult(response);
        }
    }

    // Uses the app's real registration (same resilience settings), with only the network swapped out.
    private static InventoryClient CreateClient(ScriptedHandler handler)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInventoryClient(new Uri("http://inventory.test/"));
        services.AddHttpClient<InventoryClient>().ConfigurePrimaryHttpMessageHandler(() => handler);
        return services.BuildServiceProvider().GetRequiredService<InventoryClient>();
    }

    [Fact]
    public async Task TransientFailures_AreRetried_UntilSuccess()
    {
        var handler = new ScriptedHandler(HttpStatusCode.ServiceUnavailable, HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK);

        var stock = await CreateClient(handler).GetStockAsync("SKU-1", Ct);

        stock!.Available.ShouldBe(7);
        handler.Calls.ShouldBe(3);
    }

    [Fact]
    public async Task NonTransientFailures_AreNotRetried()
    {
        var handler = new ScriptedHandler(HttpStatusCode.NotFound);

        await Should.ThrowAsync<HttpRequestException>(() => CreateClient(handler).GetStockAsync("SKU-1", Ct));

        handler.Calls.ShouldBe(1);   // a 404 won't fix itself, so retrying would only add load
    }

    [Fact]
    public async Task PersistentFailure_GivesUpAfterMaxRetries()
    {
        var handler = new ScriptedHandler(HttpStatusCode.ServiceUnavailable);

        await Should.ThrowAsync<HttpRequestException>(() => CreateClient(handler).GetStockAsync("SKU-1", Ct));

        handler.Calls.ShouldBe(5);   // 1 attempt + 4 retries
    }
}

// Exercises 3 and 4: caching and stampede protection.
public class CachingTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ServiceProvider BuildServices()
    {
        var services = new ServiceCollection();
        services.AddMemoryCache();
        services.AddHybridCache();
        services.AddSingleton<ProductDatabase>();
        services.AddSingleton<ProductCatalog>();
        services.AddSingleton<NaiveProductCatalog>();
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task SecondRead_IsServedFromCache()
    {
        using var sp = BuildServices();
        var db = sp.GetRequiredService<ProductDatabase>();
        var catalog = sp.GetRequiredService<ProductCatalog>();
        var p = db.Add("Tent", 100m);

        await catalog.GetAsync(p.Id, Ct);
        await catalog.GetAsync(p.Id, Ct);

        db.Reads.ShouldBe(1);
    }

    [Fact]
    public async Task UpdatingThePrice_InvalidatesTheCache()
    {
        using var sp = BuildServices();
        var db = sp.GetRequiredService<ProductDatabase>();
        var catalog = sp.GetRequiredService<ProductCatalog>();
        var p = db.Add("Tent", 100m);
        await catalog.GetAsync(p.Id, Ct);

        await catalog.UpdatePriceAsync(p.Id, 80m, Ct);

        (await catalog.GetAsync(p.Id, Ct))!.Price.ShouldBe(80m);   // not the stale 100
    }

    [Fact]
    public async Task Stampede_NaiveCacheHitsTheDatabaseManyTimes_HybridCacheOnce()
    {
        using var sp = BuildServices();
        var db = sp.GetRequiredService<ProductDatabase>();
        var p = db.Add("Tent", 100m);

        var naive = sp.GetRequiredService<NaiveProductCatalog>();
        await Task.WhenAll(Enumerable.Range(0, 200).Select(_ => naive.GetAsync(p.Id, Ct)));
        var naiveReads = db.Reads;

        db.ResetReads();
        var hybrid = sp.GetRequiredService<ProductCatalog>();
        await Task.WhenAll(Enumerable.Range(0, 200).Select(_ => hybrid.GetAsync(p.Id, Ct)));

        naiveReads.ShouldBeGreaterThan(50);   // nearly all 200 missed at once
        db.Reads.ShouldBe(1);                 // HybridCache let one request load it; the rest waited
    }
}
