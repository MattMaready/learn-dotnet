namespace L06.Functional;

// Exercise 2: an in-process event bus. Subscribe returns an IDisposable that unsubscribes,
// which avoids the classic event-handler memory leak.
public sealed class EventBus
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Type, List<Delegate>> _handlers = [];

    public IDisposable Subscribe<TEvent>(Action<TEvent> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        lock (_gate)
        {
            if (!_handlers.TryGetValue(typeof(TEvent), out var list))
                _handlers[typeof(TEvent)] = list = [];
            list.Add(handler);
        }
        return new Subscription(() =>
        {
            lock (_gate) _handlers[typeof(TEvent)].Remove(handler);
        });
    }

    public void Publish<TEvent>(TEvent evt)
    {
        Action<TEvent>[] snapshot;
        lock (_gate)
        {
            // Copy under the lock so handlers can unsubscribe while we're publishing.
            snapshot = _handlers.TryGetValue(typeof(TEvent), out var list)
                ? list.Cast<Action<TEvent>>().ToArray()
                : [];
        }
        foreach (var handler in snapshot) handler(evt);
    }

    private sealed class Subscription(Action unsubscribe) : IDisposable
    {
        private Action? _unsubscribe = unsubscribe;

        public void Dispose() => Interlocked.Exchange(ref _unsubscribe, null)?.Invoke();   // safe to call twice
    }
}
