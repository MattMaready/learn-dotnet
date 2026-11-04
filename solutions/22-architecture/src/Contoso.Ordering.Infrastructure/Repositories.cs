using Contoso.Ordering.Application;
using Contoso.Ordering.Domain;
using Dapper;
using Microsoft.EntityFrameworkCore;

namespace Contoso.Ordering.Infrastructure;

internal sealed class EfOrderRepository(OrderingDbContext db) : IOrderRepository
{
    public Task<Order?> GetAsync(OrderId id, CancellationToken ct) =>
        db.Orders.SingleOrDefaultAsync(o => o.Id == id, ct);   // Lines and Notes are auto-included

    public void Add(Order order) => db.Orders.Add(order);

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

// Exercise 5: the read side with Dapper. Plain SQL shaped exactly for the screen,
// no change tracking, no aggregate loading.
internal sealed class DapperOrderHistoryQuery(OrderingDbContext db) : IOrderHistoryQuery
{
    // Double-quoted identifiers and LIMIT work on both SQLite and PostgreSQL.
    // (Comparing the ID as lowercase text is only to support both providers in one sample; a
    // single-provider app would compare the column directly so the index can be used.)
    private const string Sql = """
        SELECT LOWER(CAST(o."Id" AS TEXT))                          AS "Id",
               o."PlacedAt"                                         AS "PlacedAtUnixMs",
               o."Status"                                           AS "Status",
               CAST(o."Total_Amount" AS DOUBLE PRECISION)           AS "Total",
               o."Total_Currency"                                   AS "Currency",
               (SELECT COUNT(*) FROM "OrderLines" l WHERE l."OrderId" = o."Id") AS "LineCount",
               (SELECT COUNT(*) FROM "OrderNotes" n WHERE n."OrderId" = o."Id") AS "NoteCount"
        FROM "Orders" o
        WHERE LOWER(CAST(o."CustomerId" AS TEXT)) = @customerId
        ORDER BY o."PlacedAt" DESC
        LIMIT @take
        """;

    public async Task<IReadOnlyList<OrderHistoryRow>> ForCustomerAsync(CustomerId customerId, int take, CancellationToken ct)
    {
        var connection = db.Database.GetDbConnection();
        var rows = await connection.QueryAsync<OrderHistoryRow>(new CommandDefinition(
            Sql, new { customerId = customerId.Value.ToString().ToLowerInvariant(), take }, cancellationToken: ct));
        return rows.ToList();
    }
}
