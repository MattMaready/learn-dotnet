namespace L06.Functional;

// Exercise 5: the for-loop closure gotcha.
// To see the compiler-generated closure class, set a breakpoint inside a lambda and look
// at the Locals window: captured variables live on an object named "<>c__DisplayClass...".
public static class ClosureGotcha
{
    public static string Buggy()
    {
        var actions = new List<Func<int>>();
        for (int i = 0; i < 3; i++)
        {
            actions.Add(() => i);           // every lambda captures the SAME variable i
        }
        return string.Concat(actions.Select(a => a()));   // "333"
    }

    public static string Fixed()
    {
        var actions = new List<Func<int>>();
        for (int i = 0; i < 3; i++)
        {
            int copy = i;                   // a new variable per iteration
            actions.Add(() => copy);
        }
        return string.Concat(actions.Select(a => a()));   // "012"
    }
}
