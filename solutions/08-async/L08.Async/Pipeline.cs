using System.Globalization;
using System.Threading.Channels;

namespace L08.Async;

public sealed record Sale(string Region, decimal Amount);

// Exercise 4: a three-stage channel pipeline.
//   read lines -> parse (N workers) -> aggregate
// Bounded channels provide back-pressure; each stage completes its output when its input is done.
public static class SalesPipeline
{
    public static async Task<IReadOnlyDictionary<string, decimal>> RunAsync(
        IAsyncEnumerable<string> lines, int parserCount = 2, CancellationToken ct = default)
    {
        var rawLines = Channel.CreateBounded<string>(100);
        var sales = Channel.CreateBounded<Sale>(100);

        // Stage 1: producer
        var reader = Task.Run(async () =>
        {
            try
            {
                await foreach (var line in lines.WithCancellation(ct))
                    await rawLines.Writer.WriteAsync(line, ct);
            }
            finally
            {
                rawLines.Writer.Complete();
            }
        }, ct);

        // Stage 2: parsers. The sales channel completes only when ALL parsers are done.
        var parsers = Enumerable.Range(0, parserCount).Select(_ => Task.Run(async () =>
        {
            await foreach (var line in rawLines.Reader.ReadAllAsync(ct))
            {
                var parts = line.Split(',');
                if (parts.Length == 2 &&
                    decimal.TryParse(parts[1], NumberStyles.Number, CultureInfo.InvariantCulture, out var amount))
                {
                    await sales.Writer.WriteAsync(new Sale(parts[0].Trim(), amount), ct);
                }
            }
        }, ct)).ToArray();

        var parsersDone = Task.WhenAll(parsers).ContinueWith(t =>
        {
            sales.Writer.Complete(t.Exception);   // propagate parser failures downstream
        }, ct, TaskContinuationOptions.None, TaskScheduler.Default);

        // Stage 3: single aggregator, so the dictionary needs no locking.
        var totals = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        await foreach (var sale in sales.Reader.ReadAllAsync(ct))
            totals[sale.Region] = totals.GetValueOrDefault(sale.Region) + sale.Amount;

        await Task.WhenAll(reader, parsersDone);
        return totals;
    }

    public static async IAsyncEnumerable<string> ReadLinesAsync(string path)
    {
        using var reader = new StreamReader(path);
        while (await reader.ReadLineAsync() is { } line) yield return line;
    }
}
