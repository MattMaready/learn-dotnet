using System.Collections.Concurrent;

namespace L08.Async;

public sealed record DownloadResult(string Url, long? Bytes, string? Error);

// Exercise 1: bounded-concurrency downloads with cancellation and an overall timeout.
public sealed class Downloader(HttpClient http)
{
    public async Task<IReadOnlyList<DownloadResult>> DownloadAllAsync(
        IEnumerable<string> urls,
        int maxConcurrency,
        TimeSpan overallTimeout,
        Action<DownloadResult>? onCompleted = null,
        CancellationToken cancellationToken = default)
    {
        // Linked token: cancelled by the caller (Ctrl+C) OR by the timeout, whichever comes first.
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(overallTimeout);

        var results = new ConcurrentBag<DownloadResult>();

        await Parallel.ForEachAsync(urls,
            new ParallelOptions { MaxDegreeOfParallelism = maxConcurrency, CancellationToken = cts.Token },
            async (url, ct) =>
            {
                DownloadResult result;
                try
                {
                    var bytes = await http.GetByteArrayAsync(url, ct);
                    result = new DownloadResult(url, bytes.LongLength, null);
                }
                catch (HttpRequestException ex)
                {
                    result = new DownloadResult(url, null, ex.Message);   // one bad URL shouldn't stop the rest
                }
                results.Add(result);
                onCompleted?.Invoke(result);
            });

        return results.ToList();
    }
}
