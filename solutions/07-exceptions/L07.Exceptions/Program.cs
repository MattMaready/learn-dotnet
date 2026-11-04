using System.Globalization;
using L07.Exceptions;

var invariant = CultureInfo.InvariantCulture;

Console.WriteLine("== Exercise 1: CSV import ==");
const string csv = """
    Sku,Name,Price,Stock
    A-1,Tent,199.99,4
    A-2,Stove,not-a-price,3
    A-3,Lantern,24.50
    A-4,Sleeping bag,89.00,12
    """;
var result = await CsvImporter.ImportAsync(new StringReader(csv));
Console.WriteLine(string.Format(invariant, "Imported {0} rows", result.Rows.Count));
foreach (var e in result.Errors) Console.WriteLine(string.Format(invariant, "  line {0}: {1}", e.LineNumber, e.Message));

Console.WriteLine();
Console.WriteLine("== Exercise 2: custom exception ==");
var inventory = new Inventory();
inventory.Receive("A-1", 3);
int taken = OrderDesk.TakeOrPartial(inventory, "A-1", 5);
Console.WriteLine(string.Format(invariant, "Asked for 5, got {0}", taken));

Console.WriteLine();
Console.WriteLine("== Exercise 3: SemaphoreSlim.LockAsync ==");
using var semaphore = new SemaphoreSlim(1, 1);
int counter = 0;
await Task.WhenAll(Enumerable.Range(0, 100).Select(async _ =>
{
    using (await semaphore.LockAsync())
    {
        int read = counter;
        await Task.Yield();       // without the lock, this gap would lose updates
        counter = read + 1;
    }
}));
Console.WriteLine(string.Format(invariant, "Counter: {0} (expected 100)", counter));

Console.WriteLine();
Console.WriteLine("== Exercise 4: throw; vs throw ex; ==");
Console.WriteLine("throw;");
Console.WriteLine(RethrowDemo.StackTraceWithThrow());
Console.WriteLine("throw ex;");
Console.WriteLine(RethrowDemo.StackTraceWithThrowEx());
