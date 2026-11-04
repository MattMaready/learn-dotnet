using System.Diagnostics;
using System.Text;
using L09.Runtime;

switch (args.FirstOrDefault())
{
    case "1":
        // Exercise 1: watch the GC. In another terminal run:
        //   dotnet tool install -g dotnet-counters
        //   dotnet-counters monitor -n L09.Runtime
        // Then press Enter here to switch from the wasteful version to the efficient one.
        Console.WriteLine("Allocating lots of small strings (wasteful). Press Enter to switch...");
        var stop = false;
        var worker = Task.Run(() =>
        {
            long n = 0;
            while (!Volatile.Read(ref stop))
            {
                string s = "";
                for (int i = 0; i < 100; i++) s += i;     // a new string every iteration
                n += s.Length;
            }
            return n;
        });
        Console.ReadLine();
        Volatile.Write(ref stop, true);
        await worker;
        Console.WriteLine($"Gen0 collections so far: {GC.CollectionCount(0)}");

        Console.WriteLine("Now using one reused StringBuilder. Press Enter to stop...");
        var gen0Before = GC.CollectionCount(0);
        stop = false;
        worker = Task.Run(() =>
        {
            long n = 0;
            var sb = new StringBuilder();
            while (!Volatile.Read(ref stop))
            {
                sb.Clear();
                for (int i = 0; i < 100; i++) sb.Append(i);
                n += sb.Length;
            }
            return n;
        });
        Console.ReadLine();
        Volatile.Write(ref stop, true);
        await worker;
        Console.WriteLine($"Gen0 collections during the efficient phase: {GC.CollectionCount(0) - gen0Before}");
        break;

    case "2":
        {
            var lines = LogParsers.GenerateLines(1_000_000).ToList();
            Measure("string.Split", () => LogParsers.CountWithSplit(lines));
            Measure("spans", () => LogParsers.CountWithSpans(lines));
            break;
        }

    case "3":
        Console.WriteLine(BoxingHunt.Fixed());
        break;

    case "5":
        {
            var json = JsonDemo.Serialize([new("A-1", "Tent", 199.99m, ["camping"]), new("A-2", "Stove", 49m, [])]);
            Console.WriteLine(json);
            Console.WriteLine($"Round trip count: {JsonDemo.Deserialize(json).Count}");
            break;
        }

    default:
        Console.WriteLine("Usage: dotnet run -c Release -- <1, 2, 3 or 5>. Exercise 4 is the L09.AotHello project.");
        break;
}

static void Measure(string name, Func<LogCounts> run)
{
    run();   // warm up (JIT)
    long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
    var sw = Stopwatch.StartNew();
    var counts = run();
    sw.Stop();
    long allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
    Console.WriteLine($"{name,-14} {sw.ElapsedMilliseconds,5} ms  {allocated / 1024 / 1024,6} MB allocated  " +
                      $"INFO={counts.ByLevel.GetValueOrDefault("INFO")}");
}
