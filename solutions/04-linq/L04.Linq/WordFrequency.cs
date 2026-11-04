namespace L04.Linq;

// Exercise 3: top N words in a single LINQ pipeline.
public static class WordFrequency
{
    public static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "and", "a", "an", "of", "to", "in", "is", "it", "that", "was", "i", "he", "she",
        "his", "her", "you", "for", "on", "with", "as", "at", "be", "by", "had", "have", "not",
        "but", "they", "this", "which", "from", "or", "so", "my", "me", "all", "were", "are",
    };

    public static IReadOnlyList<(string Word, int Count)> Top(string text, int count = 20) =>
        text
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)        // split on whitespace
            .Select(token => new string(token.Where(char.IsLetter).ToArray()))  // strip punctuation
            .Where(word => word.Length > 0)
            .Select(word => word.ToLowerInvariant())
            .Where(word => !StopWords.Contains(word))
            .CountBy(word => word)
            .OrderByDescending(pair => pair.Value)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Take(count)
            .Select(pair => (pair.Key, pair.Value))
            .ToList();
}
