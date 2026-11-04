using L21.Observability;
using Microsoft.Extensions.Compliance.Classification;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

// ---------- Exercise 5: redaction of classified data in logs ----------
builder.Logging.EnableRedaction();
builder.Services.AddRedaction(r => r.SetRedactor<MaskRedactor>(new DataClassificationSet(DataTaxonomy.PersonalData)));

// ---------- Exercise 1: OpenTelemetry logs, traces and metrics ----------
builder.Logging.AddOpenTelemetry(o =>
{
    o.IncludeFormattedMessage = true;
    o.IncludeScopes = true;
});

var otel = builder.Services.AddOpenTelemetry()
    .ConfigureResource(r => r.AddService("contoso-orders-api", serviceVersion: "1.0.0"))
    .WithTracing(t => t
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddSource(OrdersTelemetry.SourceName))
    .WithMetrics(m => m
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()
        .AddMeter(OrdersTelemetry.MeterName));

// Export only when a collector is configured, e.g. the Aspire Dashboard (see README):
//   OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317
if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
{
    otel.UseOtlpExporter();
}

builder.Services.AddSingleton<OrderMetrics>();
builder.Services.AddScoped<PlaceOrderHandler>();

// ---------- Exercise 4: health checks ----------
builder.Services.AddSingleton<FakeDatabase>();
builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);

builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler();

app.MapPost("/orders", async (PlaceOrderRequest request, PlaceOrderHandler handler, CancellationToken ct) =>
{
    try
    {
        return Results.Ok(new { orderId = await handler.HandleAsync(request, ct) });
    }
    catch (ArgumentOutOfRangeException ex)
    {
        return Results.Problem(ex.Message, statusCode: 400);
    }
});

// Liveness: is the process OK? Never depends on the database, or a DB blip restarts every instance.
app.MapHealthChecks("/health/live", new() { Predicate = r => r.Tags.Contains("live") });
// Readiness: can we take traffic? Includes critical dependencies.
app.MapHealthChecks("/health/ready", new() { Predicate = r => r.Tags.Contains("ready") });

if (app.Environment.IsDevelopment())
{
    // Demo switch for exercise 4: POST /dev/database?up=false
    app.MapPost("/dev/database", (bool up, FakeDatabase db) => { db.IsUp = up; return Results.Ok(new { db.IsUp }); });

    // Exercise 6: a deliberate memory leak to find with dotnet-gcdump (see README).
    app.MapGet("/dev/leak", () =>
    {
        LeakyCache.Items.Add(new byte[100_000]);
        return Results.Ok(new { leakedObjects = LeakyCache.Items.Count });
    });
}

app.Run();

public partial class Program;

internal static class LeakyCache
{
    // A static list that only ever grows: a classic leak.
    public static readonly List<byte[]> Items = [];
}
