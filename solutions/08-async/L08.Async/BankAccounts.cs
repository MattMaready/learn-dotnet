namespace L08.Async;

// Exercise 3: a race condition and three fixes.
public interface IAccount
{
    long Balance { get; }
    Task<bool> WithdrawAsync(long amount);
}

// BROKEN: read-check-write isn't atomic. Two threads can both see enough money and both withdraw.
public sealed class UnsafeAccount(long initial) : IAccount
{
    private long _balance = initial;
    public long Balance => _balance;

    public async Task<bool> WithdrawAsync(long amount)
    {
        var current = _balance;
        if (current < amount) return false;
        await Task.Yield();                // widen the race window, as real I/O would
        _balance = current - amount;
        return true;
    }
}

// Fix 1: lock. Simple, but you can't await inside it, so the critical section must be synchronous.
public sealed class LockAccount(long initial) : IAccount
{
    private readonly Lock _gate = new();
    private long _balance = initial;
    public long Balance { get { lock (_gate) return _balance; } }

    public Task<bool> WithdrawAsync(long amount)
    {
        lock (_gate)
        {
            if (_balance < amount) return Task.FromResult(false);
            _balance -= amount;
            return Task.FromResult(true);
        }
    }
}

// Fix 2: lock-free compare-and-swap loop. Retry if someone else changed the balance in between.
public sealed class InterlockedAccount(long initial) : IAccount
{
    private long _balance = initial;
    public long Balance => Interlocked.Read(ref _balance);

    public Task<bool> WithdrawAsync(long amount)
    {
        while (true)
        {
            long current = Interlocked.Read(ref _balance);
            if (current < amount) return Task.FromResult(false);
            if (Interlocked.CompareExchange(ref _balance, current - amount, current) == current)
                return Task.FromResult(true);
        }
    }
}

// Fix 3: SemaphoreSlim, the async-friendly lock. Use it when the critical section must await.
public sealed class SemaphoreAccount(long initial) : IAccount, IDisposable
{
    private readonly SemaphoreSlim _mutex = new(1, 1);
    private long _balance = initial;
    public long Balance => Interlocked.Read(ref _balance);

    public async Task<bool> WithdrawAsync(long amount)
    {
        await _mutex.WaitAsync();
        try
        {
            if (_balance < amount) return false;
            await Task.Yield();            // awaiting inside is fine here
            _balance -= amount;
            return true;
        }
        finally
        {
            _mutex.Release();
        }
    }

    public void Dispose() => _mutex.Dispose();
}

public static class AccountSimulation
{
    // 50 concurrent withdrawals of 10 from an account holding 100: exactly 10 should succeed.
    public static async Task<(int Succeeded, long FinalBalance)> RunAsync(IAccount account, int withdrawals = 50, long amount = 10)
    {
        var results = await Task.WhenAll(Enumerable.Range(0, withdrawals).Select(_ => Task.Run(() => account.WithdrawAsync(amount))));
        return (results.Count(ok => ok), account.Balance);
    }
}
