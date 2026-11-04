namespace L09.Runtime;

// Exercise 2: count log messages per level and per service.
// Line format: 2026-01-15T10:00:00Z|INFO|OrderService|Order 123 created
public sealed class LogCounts
{
    public Dictionary<string, int> ByLevel { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> ByService { get; } = new(StringComparer.Ordinal);
}

public static class LogParsers
{
    // Version 1: string.Split allocates an array plus a new string for every field of every line.
    public static LogCounts CountWithSplit(IEnumerable<string> lines)
    {
        var counts = new LogCounts();
        foreach (var line in lines)
        {
            var parts = line.Split('|');
            if (parts.Length < 4) continue;
            Increment(counts.ByLevel, parts[1]);
            Increment(counts.ByService, parts[2]);
        }
        return counts;
    }

    // Version 2: spans. Slicing allocates nothing. The dictionaries' alternate lookup
    // (.NET 9+) lets us look up by ReadOnlySpan<char>, so we only allocate a string
    // the first time we see a new level or service name.
    public static LogCounts CountWithSpans(IEnumerable<string> lines)
    {
        var counts = new LogCounts();
        var levels = counts.ByLevel.GetAlternateLookup<ReadOnlySpan<char>>();
        var services = counts.ByService.GetAlternateLookup<ReadOnlySpan<char>>();

        // Allocate the stack buffer once, outside the loop. stackalloc inside a loop
        // grows the stack on every iteration and can overflow it (analyzer CA2014).
        Span<Range> fields = stackalloc Range[5];

        foreach (var line in lines)
        {
            ReadOnlySpan<char> span = line;
            int found = span.Split(fields, '|');
            if (found < 4) continue;

            Increment(levels, span[fields[1]]);
            Increment(services, span[fields[2]]);
        }
        return counts;
    }

    private static void Increment(Dictionary<string, int> map, string key) =>
        map[key] = map.GetValueOrDefault(key) + 1;

    private static void Increment(Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> map, ReadOnlySpan<char> key)
    {
        map.TryGetValue(key, out int current);
        map[key] = current + 1;
    }

    public static IEnumerable<string> GenerateLines(int count, int seed = 1)
    {
        var random = new Random(seed);
        string[] levels = ["DEBUG", "INFO", "INFO", "INFO", "WARN", "ERROR"];
        string[] services = ["OrderService", "PaymentService", "CatalogService", "ShippingService"];
        var start = new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc);
        for (int i = 0; i < count; i++)
        {
            yield return $"{start.AddSeconds(i):O}|{levels[random.Next(levels.Length)]}|" +
                         $"{services[random.Next(services.Length)]}|Event {i} happened";
        }
    }
}
