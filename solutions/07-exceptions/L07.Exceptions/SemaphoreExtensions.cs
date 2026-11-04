namespace L07.Exceptions;

// Exercise 3: a disposable async lock.
// Usage:  using (await semaphore.LockAsync(ct)) { ... }
public static class SemaphoreExtensions
{
    public static async Task<IDisposable> LockAsync(this SemaphoreSlim semaphore, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(semaphore);
        await semaphore.WaitAsync(ct);
        return new Releaser(semaphore);
    }

    private sealed class Releaser(SemaphoreSlim semaphore) : IDisposable
    {
        private SemaphoreSlim? _semaphore = semaphore;

        // Interlocked makes a double Dispose harmless (releasing twice would corrupt the count).
        public void Dispose() => Interlocked.Exchange(ref _semaphore, null)?.Release();
    }
}
