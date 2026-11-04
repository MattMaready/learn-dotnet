namespace L04.Linq;

public static class EnumerableExtensions
{
    // Exercise 4: a custom lazy LINQ operator.
    // Argument checks run immediately (eagerly), so a null predicate throws at the call site
    // rather than later when someone happens to enumerate. The iterator itself is lazy.
    public static IEnumerable<T> WhereNot<T>(this IEnumerable<T> source, Func<T, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(predicate);
        return Iterator(source, predicate);

        static IEnumerable<T> Iterator(IEnumerable<T> source, Func<T, bool> predicate)
        {
            foreach (var item in source)
            {
                if (!predicate(item)) yield return item;
            }
        }
    }
}
