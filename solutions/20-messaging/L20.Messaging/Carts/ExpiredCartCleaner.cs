using System.Collections.Concurrent;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace L20.Messaging.Carts;

public sealed record Cart(Guid Id, DateTimeOffset UpdatedAt);

public interface ICartStore
{
    void Save(Cart cart);
    int RemoveOlderThan(DateTimeOffset cutoff);
    int Count { get; }
}

public sealed class InMemoryCartStore : ICartStore
{
    private readonly ConcurrentDictionary<Guid, Cart> _carts = new();
    public int Count => _carts.Count;
    public void Save(Cart cart) => _carts[cart.Id] = cart;

    public int RemoveOlderThan(DateTimeOffset cutoff)
    {
        var expired = _carts.Values.Where(c => c.UpdatedAt < cutoff).ToList();
        foreach (var c in expired) _carts.TryRemove(c.Id, out _);
        return expired.Count;
    }
}

// Exercise 1: a periodic job. PeriodicTimer takes a TimeProvider, so tests can fast-forward time.
public sealed class ExpiredCartCleaner(ICartStore carts, TimeProvider time, ILogger<ExpiredCartCleaner> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var removed = carts.RemoveOlderThan(time.GetUtcNow() - MaxAge);
                if (removed > 0) logger.LogInformation("Removed {Count} expired carts", removed);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One failed run must not kill the loop (or, by default, the whole host).
                logger.LogError(ex, "Cart cleanup failed; will retry next tick");
            }
        }
    }
}
