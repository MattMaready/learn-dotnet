using L04.Linq;

namespace L04.Linq.Tests;

public class DepartmentReportTests
{
    [Fact]
    public void Build_GroupsAndOrdersByTotalSalary()
    {
        List<Employee> staff =
        [
            new(1, "Ann", "Eng", 100, new(2020, 1, 1)),
            new(2, "Bo", "Eng", 200, new(2022, 1, 1)),
            new(3, "Cy", "HR", 50, new(2020, 1, 1)),
        ];

        var report = DepartmentReport.Build(staff, new DateOnly(2026, 1, 1));

        report.Select(r => r.Dept).ShouldBe(["Eng", "HR"]);
        report[0].Headcount.ShouldBe(2);
        report[0].TotalSalary.ShouldBe(300);
        report[0].TopEarner.ShouldBe("Bo");
        report[0].AverageTenureYears.ShouldBe(5.0, tolerance: 0.1);
    }
}

public class LruCacheTests
{
    [Fact]
    public void EvictsLeastRecentlyUsed()
    {
        var cache = new LruCache<string, int>(2);
        cache.Set("a", 1);
        cache.Set("b", 2);
        cache.TryGet("a", out _);
        cache.Set("c", 3);

        cache.TryGet("b", out _).ShouldBeFalse();
        cache.TryGet("a", out var a).ShouldBeTrue();
        a.ShouldBe(1);
        cache.Count.ShouldBe(2);
    }

    [Fact]
    public void Set_ExistingKey_UpdatesWithoutEvicting()
    {
        var cache = new LruCache<int, string>(2);
        cache.Set(1, "one");
        cache.Set(2, "two");
        cache.Set(1, "uno");

        cache.Count.ShouldBe(2);
        cache.TryGet(1, out var v).ShouldBeTrue();
        v.ShouldBe("uno");
    }
}

public class WordFrequencyTests
{
    [Fact]
    public void Top_IgnoresCasePunctuationAndStopWords()
    {
        var top = WordFrequency.Top("The cat! the CAT, a dog. Cat?", 2);

        top.ShouldBe([("cat", 3), ("dog", 1)]);
    }
}

public class WhereNotTests
{
    [Fact]
    public void WhereNot_IsLazy()
    {
        int calls = 0;
        var query = new[] { 1, 2, 3 }.WhereNot(n => { calls++; return n == 2; });

        calls.ShouldBe(0);
        query.ToList().ShouldBe([1, 3]);
        calls.ShouldBe(3);
    }

    [Fact]
    public void WhereNot_NullPredicate_ThrowsImmediately() =>
        Should.Throw<ArgumentNullException>(() => new[] { 1 }.WhereNot(null!));
}

public class DeferredExecutionTests
{
    [Fact]
    public void BuggyVersion_SeesEmptyList() => DeferredExecutionBug.CountPendingAfterClear_Buggy().ShouldBe(0);

    [Fact]
    public void FixedVersion_KeepsSnapshot() => DeferredExecutionBug.CountPendingAfterClear_Fixed().ShouldBe(2);
}
