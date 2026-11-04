using L04.Linq;

Console.WriteLine("== Exercise 1: department report ==");
var today = DateOnly.FromDateTime(DateTime.Today);
foreach (var d in DepartmentReport.Build(DepartmentReport.SampleData(), today))
{
    Console.WriteLine($"{d.Dept,-8} {d.Headcount,2} people  total {d.TotalSalary,12:C0}  " +
                      $"top: {d.TopEarner,-4}  avg tenure {d.AverageTenureYears,4:F1} yrs");
}

Console.WriteLine();
Console.WriteLine("== Exercise 2: LRU cache ==");
var cache = new LruCache<string, int>(2);
cache.Set("a", 1);
cache.Set("b", 2);
cache.TryGet("a", out _);   // "a" is now most recently used
cache.Set("c", 3);          // evicts "b"
Console.WriteLine($"b still cached? {cache.TryGet("b", out _)}");

Console.WriteLine();
Console.WriteLine("== Exercise 3: word frequency ==");
// Pass a path to a large text file (e.g., a Project Gutenberg book) as the first argument.
string text = args.Length > 0 && File.Exists(args[0])
    ? File.ReadAllText(args[0])
    : "It was the best of times, it was the worst of times, it was the age of wisdom, " +
      "it was the age of foolishness, it was the epoch of belief, it was the epoch of incredulity.";
foreach (var (word, count) in WordFrequency.Top(text, 10)) Console.WriteLine($"{word,-14} {count}");

Console.WriteLine();
Console.WriteLine("== Exercise 4: WhereNot is lazy ==");
var query = new[] { 1, 2, 3, 4 }.WhereNot(n =>
{
    Console.WriteLine($"  checking {n}");
    return n % 2 == 0;
});
Console.WriteLine("Query created; nothing checked yet.");
Console.WriteLine($"Result: {string.Join(", ", query)}");

Console.WriteLine();
Console.WriteLine("== Exercise 5: deferred execution bug ==");
Console.WriteLine($"Buggy: {DeferredExecutionBug.CountPendingAfterClear_Buggy()}, " +
                  $"fixed: {DeferredExecutionBug.CountPendingAfterClear_Fixed()}");
