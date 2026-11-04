using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using L21.Observability;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace L21.Observability.Tests;

public sealed class ObservabilityFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureTestServices(services => services.AddFakeLogging());   // capture logs in memory

    public FakeLogCollector Logs => Services.GetRequiredService<FakeLogCollector>();
}

public class ObservabilityTests(ObservabilityFactory factory) : IClassFixture<ObservabilityFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task PlacingAnOrder_RecordsBusinessMetrics()
    {
        var meterFactory = factory.Services.GetRequiredService<IMeterFactory>();
        using var placed = new MetricCollector<long>(meterFactory, OrdersTelemetry.MeterName, "contoso.orders.placed");
        using var value = new MetricCollector<double>(meterFactory, OrdersTelemetry.MeterName, "contoso.orders.value");

        await factory.CreateClient().PostAsJsonAsync("/orders", new PlaceOrderRequest("a@b.com", "web", 120m), Ct);

        placed.GetMeasurementSnapshot().ShouldHaveSingleItem().Value.ShouldBe(1);
        placed.LastMeasurement!.Tags["channel"].ShouldBe("web");
        value.LastMeasurement!.Value.ShouldBe(120.0);
    }

    [Fact]
    public async Task FailedOrder_IsCountedWithReason()
    {
        var meterFactory = factory.Services.GetRequiredService<IMeterFactory>();
        using var failed = new MetricCollector<long>(meterFactory, OrdersTelemetry.MeterName, "contoso.orders.failed");

        var response = await factory.CreateClient().PostAsJsonAsync("/orders", new PlaceOrderRequest("a@b.com", "mobile", -1m), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        failed.LastMeasurement!.Tags["reason"].ShouldBe(nameof(ArgumentOutOfRangeException));
    }

    [Fact]
    public async Task PlacingAnOrder_CreatesACustomSpan_InsideTheRequestSpan()
    {
        var spans = new ConcurrentBag<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name is OrdersTelemetry.SourceName or "Microsoft.AspNetCore",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = spans.Add,
        };
        ActivitySource.AddActivityListener(listener);

        await factory.CreateClient().PostAsJsonAsync("/orders", new PlaceOrderRequest("a@b.com", "web", 50m), Ct);

        var placeOrder = spans.Single(a => a.OperationName == "PlaceOrder" && (string?)a.GetTagItem("order.channel") == "web" && a.GetTagItem("order.total") is 50.0);
        placeOrder.GetTagItem("order.id").ShouldNotBeNull();
        placeOrder.Parent.ShouldNotBeNull();   // a child of the HTTP request span
    }

    [Fact]
    public async Task Logs_RedactPersonalData()
    {
        await factory.CreateClient().PostAsJsonAsync("/orders", new PlaceOrderRequest("secret.person@example.com", "web", 10m), Ct);

        var record = factory.Logs.GetSnapshot().Last(r => r.Category == typeof(PlaceOrderHandler).FullName);
        record.Level.ShouldBe(LogLevel.Information);
        record.Message.ShouldNotContain("secret.person@example.com");
        record.Message.ShouldContain("[REDACTED]");
    }

    [Fact]
    public async Task DatabaseDown_ReadinessFails_LivenessStaysHealthy()
    {
        var client = factory.CreateClient();
        try
        {
            await client.PostAsync("/dev/database?up=false", null, Ct);

            (await client.GetAsync("/health/live", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
            (await client.GetAsync("/health/ready", Ct)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        }
        finally
        {
            await client.PostAsync("/dev/database?up=true", null, Ct);
        }

        (await client.GetAsync("/health/ready", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
