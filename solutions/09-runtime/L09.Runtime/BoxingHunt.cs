namespace L09.Runtime;

// Exercise 3: the original snippet boxes in three places:
//
//   object total = 0;                                        // 1. int boxed into object (and again on every "total = ..." assignment)
//   foreach (var n in new ArrayList { 1, 2, 3 }) ...         // 2. ArrayList stores object, so each int is boxed on Add
//   Console.WriteLine(string.Format("Total: {0}", total));   // 3. string.Format takes object args (boxing if total were an int)
//
// Fixed: a typed local, a generic collection, and interpolation (which doesn't box).
public static class BoxingHunt
{
    public static string Fixed()
    {
        int total = 0;
        foreach (var n in new List<int> { 1, 2, 3 }) total += n;
        return $"Total: {total}";
    }
}
