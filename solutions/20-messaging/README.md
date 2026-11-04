# Lesson 20 solutions

To run without Docker, the "message broker" here is [InMemoryMessageBus](L20.Messaging/Messaging/MessageBus.cs). Like a real broker, it delivers at least once, and a test can make it fail to simulate an outage. The two databases (orders and inventory) are separate in-memory SQLite databases, as two services would have.

Run the full walkthrough with `dotnet run --project L20.Messaging`. Sample output:

```
Order TENT  x2  $398.00: Confirmed
Order STOVE x5  $250.00: Rejected Not enough STOVE in stock
Order TENT  x1 $5,000.00: Rejected Payment declined
Outbox: 3/3 published, 1 failed attempts while the broker was down
Stock TENT : available 8, reserved 2          <- the declined order's tent was released
TENT still has 2 reserved: the duplicate was skipped.
```

| Exercise | Where |
|---|---|
| 1. Periodic cleanup tested with `FakeTimeProvider` | [ExpiredCartCleaner.cs](L20.Messaging/Carts/ExpiredCartCleaner.cs), test in [MessagingTests.cs](L20.Messaging.Tests/MessagingTests.cs) |
| 2. Channel-based email queue | [EmailQueue.cs](L20.Messaging/Email/EmailQueue.cs). For the durable version, see below. |
| 3. Hand-rolled outbox | `PlaceOrderHandler`, `OutboxRelay` and `OutboxRelayService` in [Ordering.cs](L20.Messaging/Ordering/Ordering.cs). The demo and a test keep the broker down so the message waits in the outbox, then deliver it once the broker is back. |
| 4. Idempotent consumer (inbox) | `ReserveStockOnOrderPlaced` in [Inventory.cs](L20.Messaging/Inventory/Inventory.cs) |
| 5. Saga with compensation | [OrderSaga.cs](L20.Messaging/Ordering/OrderSaga.cs) and `ReleaseStockHandler` |

## Exercise 2: making the email queue durable with Hangfire

```powershell
dotnet add package Hangfire.AspNetCore
dotnet add package Hangfire.InMemory   # or Hangfire.SqlServer / Hangfire.PostgreSql for real durability
```

```csharp
builder.Services.AddHangfire(c => c.UseInMemoryStorage());   // swap for SQL storage
builder.Services.AddHangfireServer();

// Instead of EmailQueue.EnqueueAsync:
BackgroundJob.Enqueue<IEmailSender>(s => s.SendAsync(new EmailJob(to, subject, body), CancellationToken.None));
```

With SQL storage, a job survives a process restart and is retried automatically if it fails. The in-memory channel can't do either.

## Moving to a real broker

To use RabbitMQ (`docker run -p 5672:5672 -p 15672:15672 -d rabbitmq:4-management`), implement `IMessageBus` with the `RabbitMQ.Client` package, or replace the hand-written pieces with MassTransit v8 or Wolverine, which provide the outbox, inbox, retries and sagas for you. The handlers keep the same shape.
