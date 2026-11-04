using System.Text.Json;
using Contoso.Ordering.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Contoso.Ordering.Infrastructure;

// Exercise 4: domain events raised inside aggregates become outbox rows in the SAME
// transaction as the aggregate change. A relay (Lesson 20) publishes them afterwards.
public sealed class DomainEventsToOutboxInterceptor : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is OrderingDbContext db) MoveEventsToOutbox(db);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is OrderingDbContext db) MoveEventsToOutbox(db);
        return base.SavingChanges(eventData, result);
    }

    private static void MoveEventsToOutbox(OrderingDbContext db)
    {
        var aggregates = db.ChangeTracker.Entries()
            .Select(e => e.Entity)
            .OfType<IHasDomainEvents>()
            .Where(a => a.DomainEvents.Count > 0)
            .ToList();

        foreach (var aggregate in aggregates)
        {
            foreach (var domainEvent in aggregate.DomainEvents)
            {
                db.OutboxMessages.Add(new OutboxMessage
                {
                    Type = domainEvent.GetType().Name,
                    Payload = JsonSerializer.Serialize(domainEvent, domainEvent.GetType()),
                    OccurredAt = domainEvent.OccurredAt,
                });
            }
            aggregate.ClearDomainEvents();
        }
    }
}
