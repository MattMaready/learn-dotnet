using System.Net.Http.Json;

namespace L19.OrdersApi;

public sealed record StockLevel(string Sku, int Available);

// A typed client: callers see business methods, not HTTP details.
public sealed class InventoryClient(HttpClient http)
{
    public Task<StockLevel?> GetStockAsync(string sku, CancellationToken ct) =>
        http.GetFromJsonAsync<StockLevel>($"api/stock/{Uri.EscapeDataString(sku)}", ct);
}

public static class InventoryClientRegistration
{
    // Exercise 1: AddStandardResilienceHandler adds total timeout -> retry (with backoff and jitter)
    // -> circuit breaker -> per-attempt timeout. Tuned here for a fast-failing demo dependency.
    public static IServiceCollection AddInventoryClient(this IServiceCollection services, Uri baseAddress)
    {
        services.AddHttpClient<InventoryClient>(c => c.BaseAddress = baseAddress)
            .AddStandardResilienceHandler(o =>
            {
                o.Retry.MaxRetryAttempts = 4;
                o.Retry.Delay = TimeSpan.FromMilliseconds(200);
                o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(1);       // don't wait 5s for a slow reply...
                o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(8);  // ...but give up entirely after 8s
                o.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(10); // must be >= 2x attempt timeout
                o.CircuitBreaker.FailureRatio = 0.5;
                o.CircuitBreaker.MinimumThroughput = 10;
                o.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(15);
            });
        return services;
    }
}
