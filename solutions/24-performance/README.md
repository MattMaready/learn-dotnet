# Lesson 24 solutions

| Exercise | Where |
|---|---|
| 1. Benchmarks | [L24.Benchmarks](L24.Benchmarks/Benchmarks.cs). Run with `dotnet run -c Release --project L24.Benchmarks` and pick from the menu. |
| 2. Load test, profile, fix, re-measure | [load-test.js](L24.FastApi/load-test.js) (k6) plus the steps below |
| 3. Thread pool starvation | `/starve/blocking` vs `/starve/async` in [L24.FastApi/Program.cs](L24.FastApi/Program.cs) |
| 4. Output caching + per-user rate limiting | [L24.FastApi/Program.cs](L24.FastApi/Program.cs); tests in [FastApiTests.cs](L24.FastApi.Tests/FastApiTests.cs) |
| 5. Native AOT service | [L24.PricingAot](L24.PricingAot/Program.cs) |

## Exercise 1: sample results

From one run on a laptop (`--job short`, so expect some noise; your numbers will differ):

| Benchmark | Result |
|---|---|
| `string.Split` vs span parsing | Split: 28.5 ns, 256 B allocated. Span: 12.7 ns, 32 B (the 32 B is the final `ToString()`). |
| `Contains` on 10 items | List 16.9 ns, HashSet 5.7 ns, FrozenSet 2.2 ns |
| `Contains` on 1,000 items | List 2,294 ns, HashSet 5.4 ns, FrozenSet 4.3 ns |
| `Contains` on 100,000 items | List 190,364 ns, HashSet 4.1 ns, FrozenSet 3.0 ns |
| LINQ `Where().Select().ToList()` vs `foreach` (10,000 ints) | LINQ 6.9 µs, loop 6.5 µs, same allocations |

**What they show:**
- Lookups in a `List` grow with its size (O(n)); `HashSet` and `FrozenSet` stay flat (O(1)). `FrozenSet` is a little faster for data that's built once and read many times.
- Spans avoid most allocations, and in a hot path that's usually worth more than the time saved.
- Modern LINQ is close to a hand-written loop for simple pipelines. Rewriting LINQ as loops is rarely worth it unless a profiler points there.

## Exercises 2 and 3: load testing

Install [k6](https://k6.io/docs/get-started/installation/), start the API with `dotnet run -c Release --project L24.FastApi` (http://localhost:5024), and in another terminal run `dotnet-counters monitor -n L24.FastApi`.

```powershell
k6 run L24.FastApi/load-test.js                                         # cached endpoint: p95 well under the 150 ms goal
k6 run -e PATH=/starve/blocking -e VUS=200 L24.FastApi/load-test.js     # starvation
k6 run -e PATH=/starve/async    -e VUS=200 L24.FastApi/load-test.js     # the fix
```

With `/starve/blocking`, watch **ThreadPool Thread Count** climb slowly and **ThreadPool Queue Length** grow, while k6's latencies balloon far beyond 500 ms. With `/starve/async`, latency stays close to 500 ms and the thread count stays low.

To repeat exercise 2 against a database, point the same script at the Lesson 22 API, profile with Visual Studio's **Database** and **CPU Usage** tools (`Alt+F2`), apply a fix (an index, a projection, or `HybridCache` from Lesson 19), and run k6 again.

## Exercise 5: Native AOT

```powershell
dotnet publish L24.PricingAot -c Release -r win-x64 -o out-aot
dotnet publish L24.PricingAot -c Release -r win-x64 -p:PublishAot=false -o out-jit
```

On Windows, AOT publishing needs Visual Studio's **Desktop development with C++** workload. Or publish for Linux in a container: `dotnet publish -c Release -r linux-x64 -t:PublishContainer`. Compare the folder sizes, the startup time (`Measure-Command { .\out-aot\L24.PricingAot.exe }` until it logs "Now listening"), and memory in Task Manager.
