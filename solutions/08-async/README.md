# Lesson 08 solutions

Run one exercise with `dotnet run --project L08.Async -- <1-4>`. Press Ctrl+C to cancel.

| Exercise | Where |
|---|---|
| 1. Concurrent downloader (max 4 at a time, Ctrl+C, 10-second timeout) | [Downloader.cs](L08.Async/Downloader.cs). Ctrl+C handling is in [Program.cs](L08.Async/Program.cs). |
| 2. Async file stats with `IAsyncEnumerable` | [FileStats.cs](L08.Async/FileStats.cs) |
| 3. Bank account race and three fixes | [BankAccounts.cs](L08.Async/BankAccounts.cs). Option 3 prints timings for each. |
| 4. Three-stage channel pipeline | [Pipeline.cs](L08.Async/Pipeline.cs) |
| 5. UI deadlock demo | Not included. It needs a WinForms or WPF project (Windows only). Build one with a button whose click handler calls `.Result` on an async method, then fix it as the lesson describes. |

Tests: [L08.Async.Tests](L08.Async.Tests). The downloader tests use a fake `HttpMessageHandler`, so they don't need the network.
