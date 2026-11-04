using Microsoft.Extensions.Options;

namespace L12.Worker;

// Exercise 1: every N seconds, count files in a folder read from IOptionsMonitor.
// IOptionsMonitor sees changes to appsettings.json while the app runs (reloadOnChange is on by default).
public sealed class FolderWatchWorker(
    IOptionsMonitor<FolderWatchOptions> options,
    TimeProvider time,
    ILogger<FolderWatchWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var subscription = options.OnChange(o => logger.SettingsChanged(o.Path, o.IntervalSeconds));

        while (!stoppingToken.IsCancellationRequested)
        {
            var current = options.CurrentValue;   // read fresh each tick
            CountOnce(current.Path);
            await Task.Delay(TimeSpan.FromSeconds(current.IntervalSeconds), time, stoppingToken);
        }
    }

    internal void CountOnce(string path)
    {
        if (!Directory.Exists(path))
        {
            logger.FolderMissing(path);
            return;
        }
        logger.FolderCounted(Path.GetFullPath(path), Directory.GetFiles(path).Length);
    }
}
