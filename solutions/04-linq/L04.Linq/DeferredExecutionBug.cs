namespace L04.Linq;

// Exercise 5: a deferred-execution bug and its fix.
public static class DeferredExecutionBug
{
    // BUG: "pending" is a query, not a list. It runs again every time it's enumerated,
    // so clearing the source afterwards makes the "snapshot" empty.
    public static int CountPendingAfterClear_Buggy()
    {
        var orders = new List<string> { "pending:1", "shipped:2", "pending:3" };
        IEnumerable<string> pending = orders.Where(o => o.StartsWith("pending", StringComparison.Ordinal));

        orders.Clear();              // e.g., another part of the code resets the list

        return pending.Count();      // 0: the query ran just now, against an empty list
    }

    // FIX: materialize with ToList() to take a real snapshot at that moment.
    public static int CountPendingAfterClear_Fixed()
    {
        var orders = new List<string> { "pending:1", "shipped:2", "pending:3" };
        List<string> pending = orders.Where(o => o.StartsWith("pending", StringComparison.Ordinal)).ToList();

        orders.Clear();

        return pending.Count;        // 2
    }
}
