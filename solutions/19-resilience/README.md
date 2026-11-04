# Lesson 19 solutions

| Exercise | Where |
|---|---|
| 1. Flaky dependency + resilient typed client | [L19.FlakyInventory](L19.FlakyInventory/Program.cs) fails 30% of the time and is slow 10% of the time. [InventoryClient.cs](L19.OrdersApi/InventoryClient.cs) calls it through `AddStandardResilienceHandler`. |
| 2. Test the resilience pipeline | `ResilienceTests` in [ResilienceAndCachingTests.cs](L19.OrdersApi.Tests/ResilienceAndCachingTests.cs): fails twice then succeeds (3 calls); a 404 is not retried; a permanent 503 gives up after 5 calls |
| 3. HybridCache with invalidation (optional Redis) | [ProductCatalog.cs](L19.OrdersApi/ProductCatalog.cs); Redis is used only if `ConnectionStrings:Redis` is set |
| 4. Cache stampede | `NaiveProductCatalog` vs `ProductCatalog`; the test fires 200 concurrent reads at each |
| 5. gRPC | Not included; see the `Grpc.AspNetCore` docs linked from the lesson |

## Try exercise 1

Run both services in two terminals:

```powershell
dotnet run --project L19.FlakyInventory
dotnet run --project L19.OrdersApi
```

Then call `http://localhost:5019/stock/SKU-1` repeatedly. The inventory window shows the 503s and slow replies; the orders API keeps answering because it retries and times out slow attempts. To watch the circuit breaker open, make the inventory fail most of the time:

```powershell
dotnet run --project L19.FlakyInventory -- --Chaos:FailureRate=0.9
```

After enough failures, the orders API answers immediately with "circuit open" for 15 seconds instead of calling the inventory at all.

## Try exercise 3 with Redis

```powershell
docker run -p 6379:6379 -d redis:7
dotnet run --project L19.OrdersApi -- --ConnectionStrings:Redis=localhost:6379
```

Call `/products/sample-id` to get an ID, then `/products/{id}` twice: the first takes ~100 ms (the "database"), the second ~0 ms. `PUT /products/{id}/price?price=80` invalidates it.
