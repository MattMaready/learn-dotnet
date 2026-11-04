namespace L12.Worker;

// Exercise 5: source-generated logging. The generator writes the method bodies.
// See them in Solution Explorer: Dependencies > Analyzers > Microsoft.Extensions.Logging.Generators.
internal static partial class Log
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Folder {Path} contains {FileCount} files")]
    public static partial void FolderCounted(this ILogger logger, string path, int fileCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Folder {Path} does not exist")]
    public static partial void FolderMissing(this ILogger logger, string path);

    [LoggerMessage(Level = LogLevel.Information, Message = "Watch settings changed: path {Path}, every {IntervalSeconds}s")]
    public static partial void SettingsChanged(this ILogger logger, string path, int intervalSeconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "Removed {Count} expired entries")]
    public static partial void CleanupDone(this ILogger logger, int count);
}
