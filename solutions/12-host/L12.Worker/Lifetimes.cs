namespace L12.Worker;

// Exercise 2: three classes that are identical except for how they're registered.
public abstract class IdHolder
{
    public Guid Id { get; } = Guid.NewGuid();
    public string Short => Id.ToString()[..8];
}

public sealed class SingletonThing : IdHolder;
public sealed class ScopedThing : IdHolder;
public sealed class TransientThing : IdHolder;

public static class LifetimesDemo
{
    public static void Run(IServiceProvider root)
    {
        for (int scopeNumber = 1; scopeNumber <= 2; scopeNumber++)
        {
            using var scope = root.CreateScope();
            var sp = scope.ServiceProvider;
            Console.WriteLine($"Scope {scopeNumber}:");
            Console.WriteLine($"  singleton  {sp.GetRequiredService<SingletonThing>().Short}  {sp.GetRequiredService<SingletonThing>().Short}");
            Console.WriteLine($"  scoped     {sp.GetRequiredService<ScopedThing>().Short}  {sp.GetRequiredService<ScopedThing>().Short}");
            Console.WriteLine($"  transient  {sp.GetRequiredService<TransientThing>().Short}  {sp.GetRequiredService<TransientThing>().Short}");
        }
        Console.WriteLine();
        Console.WriteLine("Singleton: same ID everywhere. Scoped: same within a scope, new per scope. Transient: new every time.");
    }
}
