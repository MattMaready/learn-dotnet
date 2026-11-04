using L09.Runtime;

namespace L09.Runtime.Tests;

public class LogParserTests
{
    [Fact]
    public void SpanParser_MatchesSplitParser()
    {
        var lines = LogParsers.GenerateLines(10_000).Append("malformed line").ToList();

        var expected = LogParsers.CountWithSplit(lines);
        var actual = LogParsers.CountWithSpans(lines);

        actual.ByLevel.ShouldBe(expected.ByLevel, ignoreOrder: true);
        actual.ByService.ShouldBe(expected.ByService, ignoreOrder: true);
    }

    [Fact]
    public void SpanParser_AllocatesMuchLess()
    {
        var lines = LogParsers.GenerateLines(50_000).ToList();
        LogParsers.CountWithSplit(lines);   // warm up
        LogParsers.CountWithSpans(lines);

        long before = GC.GetAllocatedBytesForCurrentThread();
        LogParsers.CountWithSplit(lines);
        long splitBytes = GC.GetAllocatedBytesForCurrentThread() - before;

        before = GC.GetAllocatedBytesForCurrentThread();
        LogParsers.CountWithSpans(lines);
        long spanBytes = GC.GetAllocatedBytesForCurrentThread() - before;

        spanBytes.ShouldBeLessThan(splitBytes / 100);
    }
}

public class BoxingAndJsonTests
{
    [Fact]
    public void BoxingHunt_Fixed() => BoxingHunt.Fixed().ShouldBe("Total: 6");

    [Fact]
    public void SourceGeneratedJson_RoundTrips()
    {
        var json = JsonDemo.Serialize([new Product("A-1", "Tent", 10m, ["x"])]);

        json.ShouldContain("\"sku\"");   // camelCase from the generator options
        JsonDemo.Deserialize(json).Single().Name.ShouldBe("Tent");
    }
}
