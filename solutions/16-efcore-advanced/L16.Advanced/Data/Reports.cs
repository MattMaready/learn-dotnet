using Dapper;
using L16.Advanced.Domain;
using Microsoft.EntityFrameworkCore;

namespace L16.Advanced.Data;

// Dapper matches constructor parameter types exactly. SQLite returns COUNT as a 64-bit integer, hence long.
public sealed record MonthlyRevenue(string Month, string Currency, double Revenue, long Orders);

public sealed record OrderPageItem(Guid Id, DateTimeOffset PlacedAt, string City);

public sealed record KeysetPage(IReadOnlyList<OrderPageItem> Items, string? NextCursor);

public static class Reports
{
    // Exercise 5a: raw SQL with a CTE through EF Core's SqlQuery<T>.
    // The interpolated values become SQL parameters, so this is safe from SQL injection.
    public static Task<List<MonthlyRevenue>> MonthlyRevenueEf(AppDbContext db, DateTimeOffset since, CancellationToken ct)
    {
        long sinceMs = since.ToUnixTimeMilliseconds();
        return db.Database.SqlQuery<MonthlyRevenue>($"""
            WITH line_totals AS (
                SELECT o.Id AS OrderId,
                       strftime('%Y-%m', o.PlacedAt / 1000, 'unixepoch') AS Month,
                       l.Price_Currency AS Currency,
                       l.Price_Amount * l.Quantity AS Amount
                FROM Orders o
                JOIN OrderLine l ON l.OrderId = o.Id
                WHERE o.PlacedAt >= {sinceMs} AND o.Status <> 'Cancelled'
            )
            SELECT Month, Currency, SUM(Amount) AS Revenue, COUNT(DISTINCT OrderId) AS Orders
            FROM line_totals
            GROUP BY Month, Currency
            ORDER BY Month, Currency
            """).ToListAsync(ct);
    }

    // Exercise 5b: the same report with Dapper. You write the SQL; Dapper maps the rows.
    public static async Task<List<MonthlyRevenue>> MonthlyRevenueDapper(AppDbContext db, DateTimeOffset since, CancellationToken ct)
    {
        var connection = db.Database.GetDbConnection();   // reuse EF's connection
        const string sql = """
            WITH line_totals AS (
                SELECT o.Id AS OrderId,
                       strftime('%Y-%m', o.PlacedAt / 1000, 'unixepoch') AS Month,
                       l.Price_Currency AS Currency,
                       l.Price_Amount * l.Quantity AS Amount
                FROM Orders o
                JOIN OrderLine l ON l.OrderId = o.Id
                WHERE o.PlacedAt >= @sinceMs AND o.Status <> 'Cancelled'
            )
            SELECT Month, Currency, SUM(Amount) AS Revenue, COUNT(DISTINCT OrderId) AS Orders
            FROM line_totals
            GROUP BY Month, Currency
            ORDER BY Month, Currency
            """;
        var rows = await connection.QueryAsync<MonthlyRevenue>(
            new CommandDefinition(sql, new { sinceMs = since.ToUnixTimeMilliseconds() }, cancellationToken: ct));
        return rows.ToList();
    }

    // Exercise 6: keyset ("seek") pagination. Instead of OFFSET n, remember the last row's
    // (PlacedAt, Id) and ask for rows after it. Cost stays flat no matter how deep you page.
    public static async Task<KeysetPage> OrdersAfter(AppDbContext db, string? cursor, int pageSize, CancellationToken ct)
    {
        var query = db.Orders.AsNoTracking();

        if (cursor is not null)
        {
            var (afterPlacedAt, afterId) = DecodeCursor(cursor);
            query = query.Where(o => o.PlacedAt > afterPlacedAt || (o.PlacedAt == afterPlacedAt && o.Id.CompareTo(afterId) > 0));
        }

        var items = await query
            .OrderBy(o => o.PlacedAt).ThenBy(o => o.Id)
            .Take(pageSize + 1)                                    // one extra tells us if there's a next page
            .Select(o => new OrderPageItem(o.Id, o.PlacedAt, o.ShippingAddress.City))
            .ToListAsync(ct);

        var hasMore = items.Count > pageSize;
        if (hasMore) items.RemoveAt(items.Count - 1);
        var next = hasMore ? EncodeCursor(items[^1].PlacedAt, items[^1].Id) : null;
        return new KeysetPage(items, next);
    }

    // The OFFSET version, for comparison: the database still reads and throws away every skipped row.
    public static Task<List<OrderPageItem>> OrdersOffset(AppDbContext db, int skip, int pageSize, CancellationToken ct) =>
        db.Orders.AsNoTracking()
            .OrderBy(o => o.PlacedAt).ThenBy(o => o.Id)
            .Skip(skip).Take(pageSize)
            .Select(o => new OrderPageItem(o.Id, o.PlacedAt, o.ShippingAddress.City))
            .ToListAsync(ct);

    private static string EncodeCursor(DateTimeOffset placedAt, Guid id) =>
        Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes($"{placedAt.ToUnixTimeMilliseconds()}|{id}"));

    private static (DateTimeOffset, Guid) DecodeCursor(string cursor)
    {
        var parts = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(cursor)).Split('|');
        return (DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture)), Guid.Parse(parts[1]));
    }
}

public static class OrderSeeder
{
    public static async Task SeedAsync(AppDbContext db, int count, DateTimeOffset now, CancellationToken ct = default)
    {
        if (await db.Orders.AnyAsync(ct)) return;
        var random = new Random(7);
        string[] cities = ["Seattle", "Denver", "Austin", "Boston"];
        for (int i = 0; i < count; i++)
        {
            var currency = i % 5 == 0 ? "EUR" : "USD";
            var order = new Order(Guid.NewGuid(), new ShippingAddress("1 Main St", cities[i % cities.Length], "00000", "US"),
                now.AddDays(-random.Next(0, 180)).AddMinutes(-random.Next(0, 1440)));
            for (int l = 0; l < random.Next(1, 4); l++)
                order.AddLine($"SKU-{random.Next(1, 50)}", random.Next(1, 4), new Money(random.Next(5, 200), currency));
            order.Place();
            db.Orders.Add(order);
        }
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }
}
