using L15.EfCore.Data;
using L15.EfCore.Model;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace L15.EfCore.Tests;

// One SQLite database per test class, created by running the real migrations.
// (Lesson 23 does the same against PostgreSQL in a container.)
public sealed class SeededDatabase : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");   // lives as long as the connection is open
    public CommandCounter Counter { get; } = new();
    public DateTimeOffset Now { get; } = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

    public OrdersDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<OrdersDbContext>().UseSqlite(_connection).AddInterceptors(Counter).Options);

    public async ValueTask InitializeAsync()
    {
        await _connection.OpenAsync();
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
        await Seeder.SeedAsync(db, customers: 100, orders: 1_000, now: Now);
    }

    public async ValueTask DisposeAsync() => await _connection.DisposeAsync();
}

public class QueryLabTests(SeededDatabase database) : IClassFixture<SeededDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TopCustomers_RunsAsOneStatement_AndIsSortedDescending()
    {
        await using var db = database.CreateContext();
        database.Counter.Reset();

        var top = await QueryLab.TopCustomers(db, database.Now).ToListAsync(Ct);

        database.Counter.Count.ShouldBe(1);
        top.Count.ShouldBe(10);
        top.Select(t => t.Total).ShouldBeInOrder(SortDirection.Descending);
    }

    [Fact]
    public async Task TopCustomers_MatchesInMemoryCalculation()
    {
        await using var db = database.CreateContext();
        var since = database.Now.AddDays(-90);

        var expected = (await db.Customers.Include(c => c.Orders).ThenInclude(o => o.Lines).AsSplitQuery().ToListAsync(Ct))
            .Select(c => c.Orders.Where(o => o.PlacedAt >= since && o.Status != OrderStatus.Cancelled).Sum(o => o.Total))
            .OrderDescending()
            .First();

        var actual = (await QueryLab.TopCustomers(db, database.Now).FirstAsync(Ct)).Total;

        actual.ShouldBe(expected, tolerance: 0.01m);   // stored as REAL in SQLite, so allow rounding
    }

    [Fact]
    public async Task BigOrders_AllHaveMoreThanFiveLines()
    {
        await using var db = database.CreateContext();

        var big = await QueryLab.BigOrders(db).ToListAsync(Ct);

        big.ShouldNotBeEmpty();
        big.ShouldAllBe(o => o.LineCount > 5);
    }

    [Fact]
    public async Task CustomersWithoutOrders_FindsTheFivePercent()
    {
        await using var db = database.CreateContext();

        (await QueryLab.CustomersWithoutOrders(db).CountAsync(Ct)).ShouldBe(5);
    }

    [Fact]
    public async Task NPlusOne_UsesOneQueryPerRow_ProjectionUsesOne()
    {
        await using var db = database.CreateContext();

        database.Counter.Reset();
        var slow = await QueryLab.CustomerNamesNPlusOne(db, 20, Ct);
        var nPlusOneCount = database.Counter.Count;

        database.Counter.Reset();
        var fast = await QueryLab.CustomerNamesProjected(db, 20, Ct);

        nPlusOneCount.ShouldBe(21);
        database.Counter.Count.ShouldBe(1);
        fast.ShouldBe(slow);
    }

    [Fact]
    public async Task BulkUpdate_AndTrackedUpdate_ChangeTheSameRows()
    {
        await using var db = database.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);

        database.Counter.Reset();
        var bulk = await QueryLab.CancelStalePendingOrders(db, database.Now, Ct);
        database.Counter.Count.ShouldBe(1);   // a single UPDATE
        await tx.RollbackAsync(Ct);

        await using var tx2 = await db.Database.BeginTransactionAsync(Ct);
        var tracked = await QueryLab.CancelStalePendingOrdersTracked(db, database.Now, Ct);
        await tx2.RollbackAsync(Ct);

        bulk.ShouldBeGreaterThan(0);
        tracked.ShouldBe(bulk);
    }

    [Fact]
    public async Task RenameMigration_KeptTheData()
    {
        await using var db = database.CreateContext();

        // The column was renamed, not dropped: every customer still has a name.
        (await db.Customers.CountAsync(c => c.FullName == "", Ct)).ShouldBe(0);

        var applied = await db.Database.GetAppliedMigrationsAsync(Ct);
        applied.ShouldContain(m => m.EndsWith("_RenameCustomerNameToFullName", StringComparison.Ordinal));
    }
}
