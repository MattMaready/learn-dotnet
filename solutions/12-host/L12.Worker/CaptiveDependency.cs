namespace L12.Worker;

// Exercise 3: a captive dependency and its fix.

// A scoped service, like a DbContext: holds per-unit-of-work state.
public sealed class CacheStore
{
    private readonly Dictionary<string, DateTimeOffset> _entries = [];
    public void Add(string key, DateTimeOffset expires) => _entries[key] = expires;
    public int RemoveExpired(DateTimeOffset now)
    {
        var expired = _entries.Where(e => e.Value <= now).Select(e => e.Key).ToList();
        foreach (var key in expired) _entries.Remove(key);
        return expired.Count;
    }
}

// BROKEN (don't register this): a singleton capturing a scoped service.
// With ValidateScopes on, resolving it throws:
//   "Cannot consume scoped service 'CacheStore' from singleton 'BrokenCleanupService'."
public sealed class BrokenCleanupService(CacheStore store, TimeProvider time)
{
    public int Run() => store.RemoveExpired(time.GetUtcNow());
}

// FIXED: the singleton asks for a factory and creates a scope for each unit of work.
public sealed class CleanupService(IServiceScopeFactory scopes, TimeProvider time, ILogger<CleanupService> logger)
{
    public int Run()
    {
        using var scope = scopes.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<CacheStore>();
        var removed = store.RemoveExpired(time.GetUtcNow());
        logger.CleanupDone(removed);
        return removed;
    }
}
