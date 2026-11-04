# Lesson 07 solutions

| Exercise | Where |
|---|---|
| 1. CSV importer that collects row errors | [CsvImporter.cs](L07.Exceptions/CsvImporter.cs) |
| 2. `InsufficientStockException` and catching only that | [Inventory.cs](L07.Exceptions/Inventory.cs) (`OrderDesk.TakeOrPartial`) |
| 3. `SemaphoreSlim.LockAsync` | [SemaphoreExtensions.cs](L07.Exceptions/SemaphoreExtensions.cs) |
| 4. `throw;` vs `throw ex;` | [RethrowDemo.cs](L07.Exceptions/RethrowDemo.cs). Run `dotnet run --project L07.Exceptions` to compare the traces. |
| 5. Stricter analyzers | [L07.Exceptions.csproj](L07.Exceptions/L07.Exceptions.csproj) sets `AnalysisLevel` to `latest-recommended`. Fixing its warnings is why the exceptions have the standard constructors and why `Program.cs` formats strings with `CultureInfo.InvariantCulture`. |

Tests: [L07.Exceptions.Tests](L07.Exceptions.Tests).
