using System.Diagnostics;
using L08.Async;

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;          // don't kill the process; cancel gracefully instead
    cts.Cancel();
};

switch (args.FirstOrDefault())
{
    case "1":
        {
            using var http = new HttpClient();
            var urls = new[]
            {
                "https://learn.microsoft.com/dotnet/", "https://www.nuget.org/", "https://github.com/dotnet",
                "https://devblogs.microsoft.com/dotnet/", "https://learn.microsoft.com/aspnet/core/",
            };
            var results = await new Downloader(http).DownloadAllAsync(urls, maxConcurrency: 4,
                overallTimeout: TimeSpan.FromSeconds(10),
                onCompleted: r => Console.WriteLine(r.Error is null ? $"{r.Bytes,10:N0}  {r.Url}" : $"  FAILED  {r.Url}: {r.Error}"),
                cancellationToken: cts.Token);
            Console.WriteLine($"Done: {results.Count} URLs");
            break;
        }
    case "2":
        {
            var folder = args.ElementAtOrDefault(1) ?? AppContext.BaseDirectory + "../../../";
            await foreach (var (path, lines) in FileStats.CountLinesAsync(folder, ct: cts.Token))
                Console.WriteLine($"{lines,6}  {Path.GetFileName(path)}");
            break;
        }
    case "3":
        {
            IAccount[] accounts = [new UnsafeAccount(100), new LockAccount(100), new InterlockedAccount(100), new SemaphoreAccount(100)];
            foreach (var account in accounts)
            {
                var sw = Stopwatch.StartNew();
                var (ok, balance) = await AccountSimulation.RunAsync(account);
                Console.WriteLine($"{account.GetType().Name,-20} successful withdrawals: {ok,2}, final balance: {balance,4}  ({sw.Elapsed.TotalMilliseconds:F1} ms)");
            }
            Console.WriteLine("Correct answer: 10 successful withdrawals, balance 0. Run a few times: the unsafe one varies.");
            break;
        }
    case "4":
        {
            var file = Path.GetTempFileName();
            var random = new Random(42);
            string[] regions = ["North", "South", "East", "West"];
            await File.WriteAllLinesAsync(file, Enumerable.Range(0, 100_000)
                .Select(_ => $"{regions[random.Next(4)]},{random.Next(1, 1000)}.{random.Next(100):00}"));

            var totals = await SalesPipeline.RunAsync(SalesPipeline.ReadLinesAsync(file), parserCount: 2, cts.Token);
            foreach (var (region, total) in totals.OrderBy(t => t.Key)) Console.WriteLine($"{region,-6} {total,15:N2}");
            File.Delete(file);
            break;
        }
    default:
        Console.WriteLine("Usage: dotnet run -- <1-4> [folder for exercise 2]");
        break;
}
