using System.Diagnostics;
using L15.EfCore.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

// The query lab: applies migrations, seeds data, then runs each exercise and shows its SQL.
// Pass --sql to log every SQL statement EF runs.
var counter = new CommandCounter();
var logSql = args.Contains("--sql");

var options = new DbContextOptionsBuilder<OrdersDbContext>()
    .UseSqlite("Data Source=orders.db")
    .AddInterceptors(counter)
    .LogTo(Console.WriteLine, logSql ? LogLevel.Information : LogLevel.None)
    .Options;

await using var db = new OrdersDbContext(options);

Console.WriteLine("Applying migrations...");
await db.Database.MigrateAsync();          // fine for a local demo; see the lesson for production options

Console.WriteLine("Seeding (first run only; takes a few seconds)...");
var now = DateTimeOffset.UtcNow;
await Seeder.SeedAsync(db, now: now);
Console.WriteLine($"{await db.Customers.CountAsync()} customers, {await db.Orders.CountAsync()} orders");

Console.WriteLine();
Console.WriteLine("== Top 10 customers by spend, last 90 days ==");
Console.WriteLine(QueryLab.TopCustomers(db, now).ToQueryString());
counter.Reset();
foreach (var c in await QueryLab.TopCustomers(db, now).ToListAsync())
    Console.WriteLine($"  {c.Name,-30} {c.Total,12:C}");
Console.WriteLine($"  ({counter.Count} SQL statement)");

Console.WriteLine();
Console.WriteLine("== Orders with more than 5 lines ==");
counter.Reset();
var big = await QueryLab.BigOrders(db).Take(5).ToListAsync();
foreach (var o in big) Console.WriteLine($"  {o.PlacedAt:d} {o.CustomerName,-30} {o.LineCount} lines");
Console.WriteLine($"  ...{await QueryLab.BigOrders(db).CountAsync()} in total ({counter.Count} SQL statements for both)");

Console.WriteLine();
Console.WriteLine("== Customers with no orders ==");
counter.Reset();
var none = await QueryLab.CustomersWithoutOrders(db).ToListAsync();
Console.WriteLine($"  {none.Count} customers ({counter.Count} SQL statement)");

Console.WriteLine();
Console.WriteLine("== N+1 vs projection (200 orders) ==");
counter.Reset();
var sw = Stopwatch.StartNew();
await QueryLab.CustomerNamesNPlusOne(db, 200);
Console.WriteLine($"  N+1:        {counter.Count,4} SQL statements, {sw.ElapsedMilliseconds,4} ms");
counter.Reset();
sw.Restart();
await QueryLab.CustomerNamesProjected(db, 200);
Console.WriteLine($"  Projection: {counter.Count,4} SQL statement,  {sw.ElapsedMilliseconds,4} ms");

Console.WriteLine();
Console.WriteLine("== Bulk cancel stale pending orders ==");
counter.Reset();
await using (var tx = await db.Database.BeginTransactionAsync())
{
    var cancelled = await QueryLab.CancelStalePendingOrders(db, now);
    Console.WriteLine($"  ExecuteUpdate cancelled {cancelled} orders with {counter.Count} SQL statement");
    await tx.RollbackAsync();   // undo, so the demo can be run again
}

Console.WriteLine();
Console.WriteLine("Run with --sql to see every statement. Generate a deployable script with:");
Console.WriteLine("  dotnet ef migrations script --idempotent -o migrate.sql");
