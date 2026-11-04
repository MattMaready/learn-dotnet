using System.Runtime.CompilerServices;

namespace L08.Async;

// Exercise 2: stream results as they're produced with IAsyncEnumerable.
public static class FileStats
{
    public static async IAsyncEnumerable<(string Path, long Lines)> CountLinesAsync(
        string folder,
        string pattern = "*.cs",
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        foreach (var path in Directory.EnumerateFiles(folder, pattern, SearchOption.AllDirectories))
        {
            ct.ThrowIfCancellationRequested();
            long lines = 0;
            using var reader = new StreamReader(path);
            while (await reader.ReadLineAsync(ct) is not null) lines++;
            yield return (path, lines);
        }
    }
}
