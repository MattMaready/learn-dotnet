# Lesson 09 solutions

Run exercises in Release mode for realistic numbers: `dotnet run -c Release --project L09.Runtime -- <1, 2, 3 or 5>`.

| Exercise | Where |
|---|---|
| 1. Observe the GC | Option 1 in [Program.cs](L09.Runtime/Program.cs). Run `dotnet-counters monitor -n L09.Runtime` in another terminal while it runs. |
| 2. Span-based log parser | [LogParsers.cs](L09.Runtime/LogParsers.cs). Option 2 compares time and allocations on 1 million lines. |
| 3. Boxing hunt | [BoxingHunt.cs](L09.Runtime/BoxingHunt.cs). The comments point out each boxing site. |
| 4. Native AOT | [L09.AotHello](L09.AotHello). Publish instructions are in its `.csproj` and `Program.cs`. |
| 5. Source-generated JSON | [JsonDemo.cs](L09.Runtime/JsonDemo.cs) |

Tests: [L09.Runtime.Tests](L09.Runtime.Tests). One test checks that the span parser allocates less than 1% of what `string.Split` does.
