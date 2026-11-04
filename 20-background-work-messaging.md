# Lesson 20: Background Work and Messaging

**Goal:** Run work outside the request/response cycle and integrate services asynchronously. Learn `BackgroundService`, in-process queues, scheduled jobs, message brokers, the outbox pattern, and idempotent consumers.

**Prerequisites:** Lesson 19
**Time:** about 5 hours

---

## 1. Why background work?

HTTP requests should be fast. Move slow or unreliable work out of them:

- Sending emails, generating PDFs, resizing images
- Calling slow third-party APIs
- Periodic jobs: cleanup, reports, syncs
- Reacting to events from other services ("an order was placed → reserve stock, send confirmation, update analytics")

---

## 2. `BackgroundService`

A `BackgroundService` is a hosted service that runs for the app's lifetime, in a web app or a worker.

```csharp
public sealed class ExpiredCartCleaner(
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<ExpiredCartCleaner> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5), time);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<ShopDbContext>();
                var cutoff = time.GetUtcNow().AddHours(-24);
                var removed = await db.Carts.Where(c => c.UpdatedAt < cutoff).ExecuteDeleteAsync(stoppingToken);
                logger.LogInformation("Removed {Count} expired carts", removed);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Cart cleanup failed; will retry next tick");   // don't let one failure kill the loop
            }
        }
    }
}

builder.Services.AddHostedService<ExpiredCartCleaner>();
```

Essentials:
- Hosted services are **singletons**. Create a **scope** for scoped services like `DbContext`.
- **Catch exceptions inside the loop.** By default, an unhandled exception in `ExecuteAsync` **stops the whole host** (`BackgroundServiceExceptionBehavior.StopHost`).
- **Since .NET 10, all of `ExecuteAsync` runs on a background thread**, so `StartAsync` returns before your loop has started. In tests, don't assume the timer exists right after `StartAsync`; keep advancing a `FakeTimeProvider` until the work happens (the Lesson 20 solution shows how).
- Honor `stoppingToken` for graceful shutdown.
- **Multiple instances:** if you scale the app to 3 instances, this job runs 3 times. Use a distributed lock, a leader election, a dedicated single-instance worker, or a job scheduler.

---

## 3. In-process queues with channels

Hand work from a request to a background worker:

```csharp
public sealed record EmailJob(string To, string Subject, string Body);

public sealed class EmailQueue
{
    private readonly Channel<EmailJob> _channel = Channel.CreateBounded<EmailJob>(
        new BoundedChannelOptions(1_000) { FullMode = BoundedChannelFullMode.Wait });

    public ValueTask EnqueueAsync(EmailJob job, CancellationToken ct) => _channel.Writer.WriteAsync(job, ct);
    public IAsyncEnumerable<EmailJob> DequeueAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}

public sealed class EmailWorker(EmailQueue queue, IEmailSender sender, ILogger<EmailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await foreach (var job in queue.DequeueAllAsync(ct))
        {
            try { await sender.SendAsync(job.To, job.Subject, job.Body, ct); }
            catch (Exception ex) { logger.LogError(ex, "Failed to send email to {To}", job.To); }
        }
    }
}

builder.Services.AddSingleton<EmailQueue>();
builder.Services.AddHostedService<EmailWorker>();
```

**Limitation:** the queue lives in memory. If the process crashes or is redeployed, queued jobs are **lost**. Fine for "nice to have" work; not acceptable for anything that must happen. For durable work, use a database-backed job system or a message broker.

---

## 4. Durable jobs and scheduling

| Tool | What it gives you |
|---|---|
| **Hangfire** | Persistent fire-and-forget, delayed, and recurring (cron) jobs with retries and a dashboard; stores jobs in SQL Server/PostgreSQL/Redis |
| **Quartz.NET** | Powerful scheduler with clustering |
| **TickerQ**, **Coravel** | Lighter-weight options |
| Cloud: Azure Functions timer triggers, AWS EventBridge Scheduler, Kubernetes CronJobs | Platform-managed schedules |

```csharp
// Hangfire example
BackgroundJob.Enqueue<IInvoiceService>(s => s.GeneratePdfAsync(invoiceId, CancellationToken.None));
RecurringJob.AddOrUpdate<IReportService>("nightly-sales", s => s.SendNightlyAsync(), Cron.Daily(2));
```

---

## 5. Messaging between services

When services communicate through a **message broker**, they're decoupled in time (the consumer can be down) and in knowledge (the publisher doesn't know who listens).

| Concept | Meaning |
|---|---|
| **Command** | "Do this": sent to exactly one handler (`ReserveStock`) |
| **Event** | "This happened": published to any number of subscribers (`OrderPlaced`) |
| **Queue** | Point-to-point; each message processed by one consumer |
| **Topic / exchange** | Publish/subscribe fan-out |
| **Dead-letter queue (DLQ)** | Where messages go after repeated failures, for inspection |

Brokers you'll meet: **Azure Service Bus**, **RabbitMQ**, **Amazon SQS/SNS**, **Kafka** (event streaming/log, different semantics), **NATS**.

### Libraries

Raw broker SDKs work, but most teams use an abstraction that handles serialization, retries, DLQs, sagas, and the outbox:

- **MassTransit** (very popular; note v9+ moved to a commercial license, v8 remains open source)
- **NServiceBus** (commercial, mature)
- **Wolverine** (open source, mediator + messaging + outbox)
- **Rebus**, **Brighter**

MassTransit example:

```csharp
public sealed record OrderPlaced(Guid OrderId, Guid CustomerId, decimal Total, DateTimeOffset PlacedAt);

// Publisher
public sealed class PlaceOrderHandler(OrdersDbContext db, IPublishEndpoint bus)
{
    public async Task HandleAsync(PlaceOrder cmd, CancellationToken ct)
    {
        var order = Order.Place(cmd.CustomerId, cmd.Lines);
        db.Orders.Add(order);
        await bus.Publish(new OrderPlaced(order.Id, order.CustomerId, order.Total, order.PlacedAt), ct);
        await db.SaveChangesAsync(ct);   // with the EF outbox configured, publish + save are atomic
    }
}

// Consumer (in another service)
public sealed class ReserveStockOnOrderPlaced(InventoryDbContext db, ILogger<ReserveStockOnOrderPlaced> logger)
    : IConsumer<OrderPlaced>
{
    public async Task Consume(ConsumeContext<OrderPlaced> context)
    {
        logger.LogInformation("Reserving stock for {OrderId}", context.Message.OrderId);
        // ...
    }
}

// Registration
builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<ReserveStockOnOrderPlaced>();
    x.AddEntityFrameworkOutbox<OrdersDbContext>(o => { o.UseSqlServer(); o.UseBusOutbox(); });
    x.UsingRabbitMq((ctx, cfg) =>
    {
        cfg.Host(builder.Configuration.GetConnectionString("rabbitmq"));
        cfg.UseMessageRetry(r => r.Exponential(5, TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1), TimeSpan.FromSeconds(5)));
        cfg.ConfigureEndpoints(ctx);
    });
});
```

---

## 6. The dual-write problem and the transactional outbox

This code has a serious bug:

```csharp
db.Orders.Add(order);
await db.SaveChangesAsync(ct);                // 1. commit to DB
await bus.Publish(new OrderPlaced(...), ct);  // 2. publish. What if the process crashes between 1 and 2?
```

If the app crashes after step 1, the order exists but no one is ever told. Reverse the order and you might announce an order that was never saved. You can't have a distributed transaction across the database and the broker.

**The transactional outbox pattern** fixes it:

1. In the **same database transaction** as the business change, insert the message into an `OutboxMessages` table.
2. A background process reads unsent outbox rows, publishes them to the broker, and marks them sent.
3. If publishing fails, it retries later. The message is never lost.

```
┌───────────── one DB transaction ─────────────┐
│ INSERT Orders ...                            │
│ INSERT OutboxMessages (type, payload, ...)   │
└──────────────────────────────────────────────┘
        ▼ (background relay)
   Publish to broker → mark row as sent
```

A minimal hand-rolled version:

```csharp
public sealed class OutboxMessage
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Type { get; init; }
    public required string Payload { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
}

// When saving, convert domain events into outbox rows (e.g., in a SaveChanges interceptor)
db.OutboxMessages.Add(new OutboxMessage
{
    Type = typeof(OrderPlaced).FullName!,
    Payload = JsonSerializer.Serialize(evt),
    OccurredAt = time.GetUtcNow()
});
await db.SaveChangesAsync(ct);   // order + outbox row committed together
```

The relay is a `BackgroundService` that polls `WHERE ProcessedAt IS NULL ORDER BY OccurredAt`, publishes, and updates. MassTransit, NServiceBus, and Wolverine provide production-ready outboxes, so prefer those in real systems.

**Outbox gives at-least-once delivery**, which means a message may be delivered **more than once**. That leads to the next rule.

---

## 7. Idempotent consumers

Every consumer must handle duplicates safely. Techniques:

1. **Natural idempotency**: "set status to Shipped" is safe to repeat; "add 10 to balance" is not.
2. **Inbox / processed-messages table**: record `MessageId` in the same transaction as the handler's changes; skip if already present.
   ```csharp
   if (await db.ProcessedMessages.AnyAsync(m => m.Id == context.MessageId, ct)) return;
   // ... do work ...
   db.ProcessedMessages.Add(new ProcessedMessage(context.MessageId!.Value));
   await db.SaveChangesAsync(ct);   // unique index on Id guards against races
   ```
3. **Business keys + unique constraints**: e.g., a unique index on `(OrderId)` in a `StockReservations` table.

### Other messaging essentials

- **Ordering** is generally *not* guaranteed. Design handlers to tolerate out-of-order messages (use versions/timestamps), or use partitioning/sessions where ordering matters.
- **Poison messages**: after N retries, move to the DLQ and alert. Don't retry forever.
- **Message contracts are public APIs.** Version them carefully: add fields, don't rename or remove; consumers ignore unknown fields.
- **Sagas / process managers** coordinate multi-step workflows (reserve stock → charge payment → ship, with compensations on failure). MassTransit state machines and NServiceBus sagas implement them.

---

## 8. In-process events and the mediator pattern

Within a single service you'll often see **domain events** dispatched in-process (Lesson 22) and a **mediator** that routes requests to handlers (MediatR, Wolverine, or a small hand-written dispatcher). Note that MediatR v13+ is commercially licensed; many teams now write a tiny dispatcher or use source-generated alternatives. A mediator is optional; plain DI-injected handler classes work well.

> **Coming from Java:** `BackgroundService` ≈ Spring `@Scheduled`/`SmartLifecycle`; MassTransit/NServiceBus ≈ Spring Cloud Stream/Axon; the outbox pattern is identical (e.g., Debezium-based outbox).
>
> **Coming from Node:** channels ≈ an in-memory queue; Hangfire ≈ BullMQ; MassTransit ≈ a richer amqplib/kafkajs wrapper.

---

## Exercises

> **Worked solutions:** [solutions/20-messaging](solutions/20-messaging/README.md). Try each exercise yourself before you look.

1. **Cleanup job:** Implement `ExpiredCartCleaner` with `PeriodicTimer` and `TimeProvider`. Unit test it with `FakeTimeProvider` by advancing time and asserting the delete happened.
2. **Email queue:** Implement the channel-based email queue. Kill the process with jobs in the queue and observe the loss. Then switch to Hangfire with SQL Server/PostgreSQL storage and repeat.
3. **Outbox from scratch:** Implement a hand-rolled outbox for `OrderPlaced` with a relay `BackgroundService` publishing to RabbitMQ (`docker run -p 5672:5672 -p 15672:15672 -d rabbitmq:4-management`). Simulate a crash between commit and publish and show the message still gets delivered.
4. **Idempotent consumer:** In an Inventory service, consume `OrderPlaced` and reserve stock. Deliberately deliver the same message twice and prove stock is reserved only once.
5. **Saga (stretch):** Use MassTransit (v8) or Wolverine to orchestrate: `OrderPlaced` → `ReserveStock` → `ChargePayment` → `OrderConfirmed`, with compensation (`ReleaseStock`) if payment fails.

## Check yourself

1. What happens by default if a `BackgroundService` throws an unhandled exception?
2. Why is an in-memory channel queue unsuitable for critical work?
3. Describe the dual-write problem and how the outbox pattern solves it.
4. Why must consumers be idempotent? Name two techniques.
5. What's the difference between a command and an event?

## Further reading

- Background tasks with hosted services: https://learn.microsoft.com/aspnet/core/fundamentals/host/hosted-services
- Transactional outbox pattern: https://microservices.io/patterns/data/transactional-outbox.html
- MassTransit: https://masstransit.io/
- Wolverine: https://wolverinefx.net/
- Azure Service Bus with .NET: https://learn.microsoft.com/azure/service-bus-messaging/service-bus-dotnet-get-started-with-queues
