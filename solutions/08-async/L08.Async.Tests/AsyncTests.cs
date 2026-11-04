using System.Net;
using L08.Async;

namespace L08.Async.Tests;

public class DownloaderTests
{
    // A fake handler: no network needed. It tracks how many requests run at once.
    private sealed class FakeHandler(TimeSpan delay) : HttpMessageHandler
    {
        private int _current;
        public int MaxObserved;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            int now = Interlocked.Increment(ref _current);
            InterlockedMax(ref MaxObserved, now);
            try
            {
                await Task.Delay(delay, ct);
                return request.RequestUri!.AbsolutePath.Contains("bad", StringComparison.Ordinal)
                    ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[10]) };
            }
            finally
            {
                Interlocked.Decrement(ref _current);
            }
        }

        private static void InterlockedMax(ref int target, int value)
        {
            int seen;
            while (value > (seen = Volatile.Read(ref target)) && Interlocked.CompareExchange(ref target, value, seen) != seen) { }
        }
    }

    [Fact]
    public async Task RespectsConcurrencyLimit_AndRecordsFailures()
    {
        var handler = new FakeHandler(TimeSpan.FromMilliseconds(50));
        using var http = new HttpClient(handler);
        var urls = Enumerable.Range(0, 12).Select(i => $"http://test/{(i == 3 ? "bad" : "ok")}/{i}");

        var results = await new Downloader(http).DownloadAllAsync(urls, 4, TimeSpan.FromSeconds(10),
            cancellationToken: TestContext.Current.CancellationToken);

        results.Count.ShouldBe(12);
        results.Count(r => r.Error is not null).ShouldBe(1);
        handler.MaxObserved.ShouldBeLessThanOrEqualTo(4);
    }

    [Fact]
    public async Task OverallTimeout_Cancels()
    {
        using var http = new HttpClient(new FakeHandler(TimeSpan.FromSeconds(30)));

        await Should.ThrowAsync<OperationCanceledException>(() =>
            new Downloader(http).DownloadAllAsync(["http://test/slow"], 1, TimeSpan.FromMilliseconds(100),
                cancellationToken: TestContext.Current.CancellationToken));
    }
}

public class FileStatsTests
{
    [Fact]
    public async Task CountLines_StreamsEachFile()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(dir.FullName, "a.cs"), "1\n2\n3", TestContext.Current.CancellationToken);
            Directory.CreateDirectory(Path.Combine(dir.FullName, "sub"));
            await File.WriteAllTextAsync(Path.Combine(dir.FullName, "sub", "b.cs"), "1", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(dir.FullName, "ignored.txt"), "1", TestContext.Current.CancellationToken);

            var results = new Dictionary<string, long>();
            await foreach (var (path, lines) in FileStats.CountLinesAsync(dir.FullName, ct: TestContext.Current.CancellationToken))
                results[Path.GetFileName(path)] = lines;

            results.ShouldBe(new Dictionary<string, long> { ["a.cs"] = 3, ["b.cs"] = 1 }, ignoreOrder: true);
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }
}

public class BankAccountTests
{
    public static TheoryData<string> SafeAccounts => ["lock", "interlocked", "semaphore"];

    [Theory]
    [MemberData(nameof(SafeAccounts))]
    public async Task SafeAccounts_NeverOverdraw(string kind)
    {
        IAccount account = kind switch
        {
            "lock" => new LockAccount(100),
            "interlocked" => new InterlockedAccount(100),
            _ => new SemaphoreAccount(100),
        };

        var (succeeded, balance) = await AccountSimulation.RunAsync(account);

        succeeded.ShouldBe(10);
        balance.ShouldBe(0);
    }
}

public class PipelineTests
{
    private static async IAsyncEnumerable<string> Lines(params string[] lines)
    {
        foreach (var line in lines)
        {
            await Task.Yield();
            yield return line;
        }
    }

    [Fact]
    public async Task Aggregates_AndSkipsBadLines()
    {
        var totals = await SalesPipeline.RunAsync(
            Lines("North,10.50", "south,4", "North,1.50", "garbage", "South,x"), parserCount: 3,
            TestContext.Current.CancellationToken);

        totals["North"].ShouldBe(12.00m);
        totals["South"].ShouldBe(4m);
        totals.Count.ShouldBe(2);
    }
}
