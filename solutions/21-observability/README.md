# Lesson 21 solutions

Run with `dotnet run --project L21.Observability` (http://localhost:5021).

| Exercise | Where |
|---|---|
| 1. OpenTelemetry + Aspire Dashboard | [Program.cs](L21.Observability/Program.cs); the custom `PlaceOrder` span is in [Orders.cs](L21.Observability/Orders.cs) |
| 2. Cross-service trace | See below |
| 3. Business metrics | [Telemetry.cs](L21.Observability/Telemetry.cs) (`OrderMetrics`) |
| 4. Live and ready health checks | [Health.cs](L21.Observability/Health.cs) and [Program.cs](L21.Observability/Program.cs). `POST /dev/database?up=false` "takes the database down". |
| 5. Redaction | `[PersonalData]` and `MaskRedactor` in [Orders.cs](L21.Observability/Orders.cs); `EnableRedaction`/`AddRedaction` in Program.cs |
| 6. Find a memory leak | `/dev/leak` in Program.cs; see below |

[ObservabilityTests.cs](L21.Observability.Tests/ObservabilityTests.cs) checks each signal in code: metric values with `MetricCollector`, the span and its parent with an `ActivityListener`, the masked email with `FakeLogCollector`, and the health endpoints.

## Exercise 1: see it in the Aspire Dashboard

```powershell
docker run --rm -it -p 18888:18888 -p 4317:18889 mcr.microsoft.com/dotnet/aspire-dashboard:latest
```

Run the API with the **"http + Aspire Dashboard"** launch profile (it sets `OTEL_EXPORTER_OTLP_ENDPOINT`), or:

```powershell
$env:OTEL_EXPORTER_OTLP_ENDPOINT="http://localhost:4317"; dotnet run --project L21.Observability
```

Post a few orders, then open http://localhost:18888 (log in with the token printed by the container). Under **Traces** you'll see each request with its `PlaceOrder` child span; under **Metrics**, `contoso.orders.placed` and `contoso.orders.value`; under **Structured logs**, the order log line with the email shown as `[REDACTED]`.

```http
POST http://localhost:5021/orders
Content-Type: application/json

{ "customerEmail": "ada@example.com", "channel": "web", "total": 120 }
```

## Exercise 2: cross-service traces

Add the same OpenTelemetry setup to the Lesson 19 services (`L19.OrdersApi` and `L19.FlakyInventory`) and point both at the dashboard. Because `HttpClient` and ASP.NET Core propagate the W3C `traceparent` header automatically, a call to `/stock/{sku}` shows as one trace that crosses both services, including every retry. Lesson 25 does this for you with Aspire.

## Exercise 6: find the leak

```powershell
dotnet tool install -g dotnet-gcdump
dotnet run --project L21.Observability
# call /dev/leak a few hundred times, e.g.:
1..300 | % { Invoke-RestMethod http://localhost:5021/dev/leak | Out-Null }
dotnet-gcdump collect -n L21.Observability
```

Open the `.gcdump` file in Visual Studio. Sort by **Inclusive Size**: `byte[]` dominates, and **Paths to Root** leads to `LeakyCache.Items`, a static list that only grows.
