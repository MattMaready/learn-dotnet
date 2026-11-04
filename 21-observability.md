# Lesson 21: Observability: Logging, Tracing, Metrics, and Health

**Goal:** Make your services explain themselves in production. Instrument with OpenTelemetry for logs, distributed traces, and metrics; add custom telemetry for business operations; and expose health checks for orchestrators.

**Prerequisites:** Lesson 20
**Time:** about 4 hours

---

## 1. The three signals

| Signal | Answers | .NET API |
|---|---|---|
| **Logs** | "What happened, in detail?" | `ILogger` |
| **Traces** | "Where did this request go, and where was time spent?" | `System.Diagnostics.Activity` / `ActivitySource` |
| **Metrics** | "How is the system behaving overall (rates, latencies, saturation)?" | `System.Diagnostics.Metrics.Meter` |

**OpenTelemetry (OTel)** is the vendor-neutral standard for collecting and exporting all three. .NET's built-in APIs are OTel-compatible, and ASP.NET Core, `HttpClient`, EF Core, gRPC, Redis clients, and others emit telemetry already. You just collect and export it.

Backends you can export to: **Azure Monitor / Application Insights**, Grafana (Loki, Tempo, Prometheus/Mimir), Jaeger, Zipkin, Datadog, New Relic, Honeycomb, Elastic, Seq, and the **Aspire Dashboard** for local development (Lesson 25).

---

## 2. Set up OpenTelemetry

```powershell
dotnet add package OpenTelemetry.Extensions.Hosting
dotnet add package OpenTelemetry.Exporter.OpenTelemetryProtocol
dotnet add package OpenTelemetry.Instrumentation.AspNetCore
dotnet add package OpenTelemetry.Instrumentation.Http
dotnet add package OpenTelemetry.Instrumentation.Runtime
```

```csharp
builder.Logging.AddOpenTelemetry(o =>
{
    o.IncludeFormattedMessage = true;
    o.IncludeScopes = true;
});

builder.Services.AddOpenTelemetry()
    .ConfigureResource(r => r.AddService(
        serviceName: "contoso-orders-api",
        serviceVersion: typeof(Program).Assembly.GetName().Version?.ToString()))
    .WithTracing(t => t
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddSource("Microsoft.EntityFrameworkCore")   // EF Core emits activities
        .AddSource(OrdersTelemetry.SourceName))       // your own spans
    .WithMetrics(m => m
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()
        .AddMeter(OrdersTelemetry.MeterName))         // your own metrics
    .UseOtlpExporter();   // exports all signals via OTLP; endpoint from OTEL_EXPORTER_OTLP_ENDPOINT
```

Run the **Aspire Dashboard** locally as a standalone container to see everything:

```powershell
docker run --rm -it -p 18888:18888 -p 4317:18889 mcr.microsoft.com/dotnet/aspire-dashboard:latest
```

Set `OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317` in `launchSettings.json`, run your app, and open `http://localhost:18888` (use the login token printed in the container output).

(In Lesson 25, Aspire's **ServiceDefaults** project sets all of this up for you. It's worth knowing what it does underneath.)

---

## 3. Distributed tracing

A **trace** is the full journey of one request across services. It's made of **spans** (`Activity` in .NET), each with a name, start/end time, attributes (tags), status, and parent. The **W3C `traceparent` header** carries context across HTTP calls; `HttpClient` and ASP.NET Core propagate it automatically. Message libraries (MassTransit, Azure Service Bus SDK) propagate it through message headers.

Result: one trace view shows `POST /orders` → SQL insert → `POST inventory/reservations` → message publish → consumer in another service → its SQL, with timings.

### Custom spans

```csharp
public static class OrdersTelemetry
{
    public const string SourceName = "Contoso.Orders";
    public const string MeterName = "Contoso.Orders";

    public static readonly ActivitySource Source = new(SourceName);
}

public sealed class PlaceOrderHandler(...)
{
    public async Task<Result<Guid>> HandleAsync(PlaceOrder cmd, CancellationToken ct)
    {
        using var activity = OrdersTelemetry.Source.StartActivity("PlaceOrder");
        activity?.SetTag("order.customer_id", cmd.CustomerId);
        activity?.SetTag("order.line_count", cmd.Lines.Count);

        try
        {
            var orderId = ...;
            activity?.SetTag("order.id", orderId);
            return orderId;
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity?.AddException(ex);
            throw;
        }
    }
}
```

`StartActivity` returns `null` when nothing is listening, which is why the `?.` matters and why it's nearly free when tracing is off.

Use OTel **semantic conventions** for attribute names where they exist (`http.request.method`, `db.system`, `messaging.system`, ...).

### Logs ↔ traces correlation

When logging inside an active span, OTel attaches `TraceId` and `SpanId` to the log record. In your backend you can jump from a log line to its full trace and back. This is the single most useful debugging capability in distributed systems.

---

## 4. Metrics

Use `System.Diagnostics.Metrics` with `IMeterFactory` (DI-friendly and testable):

```csharp
public sealed class OrderMetrics
{
    private readonly Counter<long> _ordersPlaced;
    private readonly Histogram<double> _orderValue;
    private readonly UpDownCounter<int> _ordersInProgress;

    public OrderMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(OrdersTelemetry.MeterName);
        _ordersPlaced = meter.CreateCounter<long>("contoso.orders.placed", unit: "{order}",
            description: "Number of orders placed");
        _orderValue = meter.CreateHistogram<double>("contoso.orders.value", unit: "USD");
        _ordersInProgress = meter.CreateUpDownCounter<int>("contoso.orders.in_progress");
    }

    public void OrderPlaced(string channel, decimal total)
    {
        var tags = new TagList { { "channel", channel } };
        _ordersPlaced.Add(1, tags);
        _orderValue.Record((double)total, tags);
    }

    public IDisposable TrackInProgress()
    {
        _ordersInProgress.Add(1);
        return new Releaser(_ordersInProgress);
    }

    private sealed class Releaser(UpDownCounter<int> c) : IDisposable { public void Dispose() => c.Add(-1); }
}

builder.Services.AddSingleton<OrderMetrics>();
```

| Instrument | Use for |
|---|---|
| `Counter<T>` | Things that only go up: requests, orders, errors |
| `UpDownCounter<T>` | Things that go up and down: queue length, active connections |
| `Histogram<T>` | Distributions: latencies, sizes, amounts (for percentiles) |
| `ObservableGauge<T>` | Values sampled on demand: cache size, pool usage |

**Watch cardinality:** each unique combination of tag values creates a time series. Never tag metrics with user IDs, order IDs, or raw URLs. Those belong in traces and logs.

Inspect metrics locally without a backend: `dotnet-counters monitor -n Contoso.Orders.Api --counters Contoso.Orders,Microsoft.AspNetCore.Hosting`.

### What to measure: RED and USE

- **RED** (for services): **R**ate, **E**rrors, **D**uration of requests. ASP.NET Core's built-in `http.server.request.duration` histogram gives you all three.
- **USE** (for resources): **U**tilization, **S**aturation, **E**rrors: CPU, memory, thread pool queue length, DB connection pool, queue depth.
- **Business metrics**: orders placed, payment failures, sign-ups. Often the most valuable dashboards.

Define **SLOs** (e.g., "99.5% of `POST /orders` succeed within 500 ms over 30 days") and alert on SLO burn rate rather than on every spike.

---

## 5. Logging in production

Lesson 12 covered the API. Production practices:

- **Structured logs only**, exported via OTel (or Serilog sinks).
- **Levels**: `Information` for significant business events, `Warning` for handled problems, `Error` for failures needing attention. Keep `Debug` off in production but switchable at runtime via configuration.
- **Never log secrets, tokens, passwords, or full payment data.** Use the **`Microsoft.Extensions.Compliance.Redaction`** package with data classification attributes to redact PII automatically.
- **Don't log and rethrow** at every layer (duplicate noise). Log once at the boundary that handles the error.
- **Sampling**: high-volume services sample traces (e.g., keep 10% plus all errors) to control cost. Configure via the OTel sampler or in the OTel Collector.

### Request logging

```csharp
builder.Services.AddHttpLogging(o =>
{
    o.LoggingFields = HttpLoggingFields.RequestMethod | HttpLoggingFields.RequestPath |
                      HttpLoggingFields.ResponseStatusCode | HttpLoggingFields.Duration;
    o.CombineLogs = true;
});
app.UseHttpLogging();
```

Avoid logging request/response bodies in production (PII and cost).

---

## 6. Health checks

Orchestrators (Kubernetes, Azure Container Apps, App Service, load balancers) need to know whether an instance is **alive** and **ready** for traffic.

```powershell
dotnet add package AspNetCore.HealthChecks.SqlServer
dotnet add package AspNetCore.HealthChecks.Redis
```

```csharp
builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddDbContextCheck<OrdersDbContext>(tags: ["ready"])
    .AddRedis(builder.Configuration.GetConnectionString("Redis")!, tags: ["ready"])
    .AddCheck<InventoryApiHealthCheck>("inventory-api", tags: ["ready"]);

app.MapHealthChecks("/health/live", new() { Predicate = r => r.Tags.Contains("live") }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new() { Predicate = r => r.Tags.Contains("ready") }).AllowAnonymous();
```

- **Liveness**: "is the process healthy?" Keep it trivial. If it fails, the orchestrator **restarts** the container. Never include dependencies here, or a database blip restarts every instance.
- **Readiness**: "can it serve traffic now?" Include critical dependencies. If it fails, the instance is taken out of the load balancer but not restarted.
- Don't expose detailed health output publicly; it reveals infrastructure details.

Custom check:

```csharp
public sealed class InventoryApiHealthCheck(IHttpClientFactory factory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        var client = factory.CreateClient("inventory");
        using var response = await client.GetAsync("health/live", ct);
        return response.IsSuccessStatusCode
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Degraded($"Inventory returned {(int)response.StatusCode}");
    }
}
```

---

## 7. Diagnostics tools for when things go wrong

| Tool | Use |
|---|---|
| `dotnet-counters` | Live metrics (CPU, GC, thread pool, requests) |
| `dotnet-trace` | CPU sampling / event traces; open in Visual Studio or PerfView |
| `dotnet-dump` | Capture and analyze memory dumps (hangs, leaks) |
| `dotnet-gcdump` | Heap snapshots for memory leaks |
| Visual Studio Diagnostic Tools / Profiler | CPU, memory, async, database tool (Lesson 24) |
| Application Insights Profiler / Snapshot Debugger | Production profiling in Azure |

> **Coming from Java:** `ActivitySource` ≈ OTel Java `Tracer`, `Meter` ≈ Micrometer/OTel meters; `dotnet-dump`/`dotnet-trace` ≈ `jcmd`/JFR; health checks ≈ Spring Boot Actuator.
>
> **Coming from Node:** OTel works the same way conceptually; .NET's advantage is that the runtime and frameworks emit telemetry natively without monkey-patching.

---

## Exercises

> **Worked solutions:** [solutions/21-observability](solutions/21-observability/README.md). Try each exercise yourself before you look.

1. **Instrument the Order API:** Add OpenTelemetry with the Aspire Dashboard as the backend. Place an order and find its trace, including the SQL statements and outgoing HTTP calls.
2. **Cross-service trace:** Call the inventory service from Lesson 19 and the message consumer from Lesson 20. Verify that one trace spans all three, including the asynchronous message hop.
3. **Business metrics:** Implement `OrderMetrics`. Build a simple dashboard (Aspire Dashboard or Grafana) showing orders/minute by channel and the p95 order value.
4. **Health checks:** Add live and ready endpoints. Stop the database container and observe `/health/ready` turn unhealthy while `/health/live` stays healthy.
5. **Redaction:** Log a `Customer` object containing an email and phone number. Configure redaction so they appear masked in the output.
6. **Diagnose a leak:** Add an endpoint that leaks memory (adds to a static list on every call). Load it with a tool like `bombardier` or `k6`, capture a `dotnet-gcdump`, open it in Visual Studio, and find the culprit.

## Check yourself

1. What question does each of logs, traces, and metrics answer best?
2. How does trace context flow from one service to another over HTTP and over a message broker?
3. Why must you avoid high-cardinality metric tags?
4. What's the difference between liveness and readiness checks, and why shouldn't liveness check the database?
5. What are RED and USE?

## Further reading

- .NET observability with OpenTelemetry: https://learn.microsoft.com/dotnet/core/diagnostics/observability-with-otel
- Distributed tracing: https://learn.microsoft.com/dotnet/core/diagnostics/distributed-tracing
- Metrics: https://learn.microsoft.com/dotnet/core/diagnostics/metrics
- Health checks: https://learn.microsoft.com/aspnet/core/host-and-deploy/health-checks
- Aspire Dashboard (search "standalone dashboard"): https://aspire.dev/
