# Lesson 22: Application Architecture

**Goal:** Structure large .NET applications so they stay maintainable as teams and requirements grow. Compare layered, Clean, and Vertical Slice architectures; apply DDD tactical patterns; use CQRS where it helps; and understand modular monoliths versus microservices.

**Prerequisites:** Lesson 21
**Time:** about 5 hours (plus reading)

---

## 1. What architecture is for

Architecture is about managing **change** and **complexity**:

- Keep business rules independent of frameworks, databases, and UIs so each can change separately.
- Make it obvious where code belongs, so a team of 30 can work without stepping on each other.
- Make the important things (business rules) easy to test.

There's no single right architecture. A CRUD admin tool and a trading platform need different amounts of structure. **Match the structure to the complexity of the domain.**

---

## 2. Traditional layered (N-tier)

```
Presentation (API/UI)  →  Business Logic  →  Data Access  →  Database
```

Simple and familiar. The problem: business logic depends on data access, so database concerns leak upward and the domain is hard to test without a database.

---

## 3. Clean Architecture (Onion / Hexagonal / Ports and Adapters)

**Dependencies point inward.** The domain depends on nothing; infrastructure depends on the application's abstractions.

```
          ┌──────────────────────────────────────────┐
          │  Api (host)  ·  Infrastructure (EF, HTTP, │
          │  messaging, email)                        │
          │    ┌──────────────────────────────────┐   │
          │    │  Application (use cases,          │   │
          │    │  interfaces/ports, DTOs)          │   │
          │    │    ┌──────────────────────────┐   │   │
          │    │    │  Domain (entities, value │   │   │
          │    │    │  objects, domain events, │   │   │
          │    │    │  business rules)         │   │   │
          │    │    └──────────────────────────┘   │   │
          │    └──────────────────────────────────┘   │
          └──────────────────────────────────────────┘
```

| Project | Contains | References |
|---|---|---|
| `Contoso.Orders.Domain` | Entities, value objects, domain events, domain exceptions | nothing (maybe a SharedKernel) |
| `Contoso.Orders.Application` | Use-case handlers, ports (`IOrderRepository`, `IPaymentGateway`, `IEmailSender`), validation, DTOs | Domain |
| `Contoso.Orders.Infrastructure` | `DbContext`, repositories, HTTP clients, message bus, email | Application, Domain |
| `Contoso.Orders.Api` | Endpoints, DI composition, middleware | Application, Infrastructure (only for registration) |

**Dependency inversion** is the key mechanism: `Application` defines `IPaymentGateway`; `Infrastructure` implements `StripePaymentGateway`; the `Api` project wires them together in DI.

**Strengths:** testable core, swappable infrastructure, clear rules.
**Weaknesses:** a lot of projects and indirection; a single feature touches 4 projects; easy to over-abstract (interfaces with one implementation everywhere, pass-through layers).

---

## 4. Vertical Slice Architecture

Instead of organizing by **technical layer**, organize by **feature**. Each slice contains everything for one use case: endpoint, request/response, validation, handler, and data access.

```
Contoso.Orders.Api/
  Features/
    Orders/
      PlaceOrder.cs        // request, validator, handler, endpoint mapping, all in one file
      CancelOrder.cs
      GetOrderById.cs
      ListOrders.cs
    Customers/
      RegisterCustomer.cs
  Domain/                  // shared entities and rules
  Infrastructure/          // DbContext, external clients
```

```csharp
namespace Contoso.Orders.Api.Features.Orders;

public static class CancelOrder
{
    public sealed record Command(Guid OrderId, string Reason);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }

    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/orders/{id:guid}/cancel", async (Guid id, CancelRequest body, Handler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new Command(id, body.Reason), ct)).Match<IResult>(
                _ => TypedResults.NoContent(),
                error => error.ToProblem()))
        .WithTags("Orders")
        .RequireAuthorization();

    public sealed record CancelRequest(string Reason);

    public sealed class Handler(OrdersDbContext db, ICurrentUser user, TimeProvider time)
    {
        public async Task<Result<Unit>> HandleAsync(Command cmd, CancellationToken ct)
        {
            var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == cmd.OrderId, ct);
            if (order is null) return Errors.Order.NotFound(cmd.OrderId);
            if (order.CustomerUserId != user.Id) return Errors.Order.NotFound(cmd.OrderId);   // don't reveal existence

            var result = order.Cancel(cmd.Reason, time.GetUtcNow());
            if (!result.IsSuccess) return result;

            await db.SaveChangesAsync(ct);
            return Unit.Value;
        }
    }
}
```

(`Result<T>` and `Error` are from Lesson 06. `Unit` is an empty "no value" type: `public readonly record struct Unit { public static readonly Unit Value = new(); }`. `Errors` is a static class of predefined `Error` values such as `Errors.Order.NotFound(id)`.)

**Strengths:** high cohesion (change one feature in one place), little ceremony, each slice can choose its own approach (EF for writes, raw SQL for a complex read).
**Weaknesses:** needs discipline to avoid duplicated business logic across slices. Push shared rules **into the domain model**, not into "helper" services.

**Practical recommendation:** many experienced .NET teams combine them: a rich **Domain** project (Clean Architecture's core) plus **vertical slices** for the application/API layer, using `DbContext` directly in handlers.

---

## 5. Domain-Driven Design (DDD) tactical patterns

DDD pays off when the business domain is complex. Its tactical building blocks:

| Pattern | What it is | Example |
|---|---|---|
| **Entity** | Has identity that persists over time | `Order`, `Customer` |
| **Value object** | Defined by its values, immutable, no identity | `Money`, `Address`, `EmailAddress`, `DateRange` |
| **Aggregate** | A cluster of objects treated as one unit for changes, with one **aggregate root** that enforces invariants | `Order` (root) + `OrderLine`s |
| **Domain event** | Something meaningful that happened in the domain | `OrderPlaced`, `OrderCancelled` |
| **Domain service** | Domain logic that doesn't fit one entity | `PricingService` combining customer tier + promotions |
| **Repository** | Loads and saves whole aggregates | `IOrderRepository.GetAsync(OrderId)` |

### A rich aggregate

```csharp
public sealed class Order : AggregateRoot<OrderId>
{
    private readonly List<OrderLine> _lines = [];

    private Order() { }   // EF

    public CustomerId CustomerId { get; private set; }
    public OrderStatus Status { get; private set; }
    public Money Total { get; private set; } = Money.Zero("USD");
    public IReadOnlyList<OrderLine> Lines => _lines;

    public static Result<Order> Place(CustomerId customerId, IReadOnlyCollection<NewLine> lines, DateTimeOffset now)
    {
        if (lines.Count == 0) return Errors.Order.Empty;
        if (lines.Select(l => l.Price.Currency).Distinct().Count() > 1) return Errors.Order.MixedCurrencies;

        var order = new Order { Id = OrderId.New(), CustomerId = customerId, Status = OrderStatus.Placed };
        foreach (var l in lines) order._lines.Add(new OrderLine(l.Sku, l.Quantity, l.Price));
        order.Total = order._lines.Select(l => l.Subtotal).Aggregate((a, b) => a + b);

        order.Raise(new OrderPlaced(order.Id, customerId, order.Total, now));
        return order;
    }

    public Result<Unit> Cancel(string reason, DateTimeOffset now)
    {
        if (Status is OrderStatus.Shipped or OrderStatus.Delivered) return Errors.Order.AlreadyShipped;
        if (Status == OrderStatus.Cancelled) return Unit.Value;   // idempotent

        Status = OrderStatus.Cancelled;
        Raise(new OrderCancelled(Id, reason, now));
        return Unit.Value;
    }
}

public abstract class AggregateRoot<TId>
{
    private readonly List<IDomainEvent> _events = [];
    public TId Id { get; protected set; } = default!;
    public IReadOnlyList<IDomainEvent> DomainEvents => _events;
    protected void Raise(IDomainEvent e) => _events.Add(e);
    public void ClearDomainEvents() => _events.Clear();
}
```

Notice:
- **No public setters.** State changes only through methods that enforce rules.
- **Invalid states are unrepresentable**: you can't create an empty order or ship a cancelled one.
- **Domain events** are raised inside the aggregate and dispatched after saving (often via a `SaveChanges` interceptor that writes them to the **outbox**, Lesson 20).
- The domain has **no reference** to EF Core, ASP.NET Core, or logging.

### Aggregate design rules

1. Protect invariants **inside** an aggregate boundary.
2. Keep aggregates **small**.
3. Reference other aggregates **by ID** (`CustomerId`), not by object reference.
4. Change **one aggregate per transaction**; coordinate across aggregates with domain events (eventual consistency).

### Strategic DDD (briefly)

- **Ubiquitous language**: code uses the same terms as the business.
- **Bounded contexts**: "Customer" in Sales and "Customer" in Support can be different models. Each bounded context is a natural boundary for a module or service.
- **Context mapping**: how bounded contexts integrate (events, APIs, anti-corruption layers).

Read *Domain-Driven Design Distilled* (Vaughn Vernon) for a short, practical introduction.

---

## 6. CQRS (Command Query Responsibility Segregation)

Separate **commands** (change state; go through the domain model) from **queries** (read state; optimized for the screen).

```
Commands:  Endpoint → Handler → Aggregate (rules) → DbContext → DB
Queries:   Endpoint → Handler → projection (AsNoTracking/Select, Dapper, or a read model) → DTO
```

Benefits: rich domain logic where it matters, fast simple reads where it doesn't, and independent optimization. You don't need separate databases to do CQRS; most systems use one database with different code paths. Separate read stores (and **event sourcing**, where state is derived from a log of events, e.g., with **Marten** on PostgreSQL) are advanced options for specific needs.

---

## 7. Modular monolith vs. microservices

| | Modular monolith | Microservices |
|---|---|---|
| Deployment | One deployable | Many independent deployables |
| Boundaries | Modules (bounded contexts) inside one solution, enforced by project references and tests | Network boundaries |
| Data | One database, schema per module | Database per service |
| Complexity | Low operational complexity | High: networking, distributed data, observability, versioning |
| Good when | Most teams and most products, especially early | Many teams needing independent deployment and scaling, mature DevOps |

**Recommendation:** start with a **well-modularized monolith**. Enforce boundaries so modules could be extracted later if needed:

```
src/
  Modules/
    Ordering/
      Contoso.Ordering.Domain, .Application, .Infrastructure, .Contracts (public events/APIs)
    Catalog/
      ...
    Billing/
      ...
  Contoso.Host/   // composes all modules into one ASP.NET Core app
```

Rules: modules talk through their **`.Contracts`** project (public interfaces and integration events) only, never by reaching into another module's internals or tables.

### Enforce architecture with tests

```csharp
// Using NetArchTest.Rules or ArchUnitNET
[Fact]
public void Domain_ShouldNotDependOn_Infrastructure()
{
    var result = Types.InAssembly(typeof(Order).Assembly)
        .ShouldNot().HaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Contoso.Orders.Infrastructure")
        .GetResult();

    result.IsSuccessful.ShouldBeTrue();
}

[Fact]
public void Ordering_ShouldNotReference_BillingInternals()
{
    var result = Types.InNamespace("Contoso.Ordering")
        .ShouldNot().HaveDependencyOn("Contoso.Billing.Domain")
        .GetResult();

    result.IsSuccessful.ShouldBeTrue();
}
```

---

## 8. Cross-cutting concerns

Keep handlers focused on business logic. Handle cross-cutting concerns once:

| Concern | Where |
|---|---|
| Validation | Endpoint filters / pipeline behavior |
| Authorization | Policies + resource handlers (Lesson 17) |
| Logging/tracing | Middleware, OTel, `ActivitySource` around handlers |
| Transactions / unit of work | `SaveChanges` at end of command handler, or a pipeline behavior |
| Domain event dispatch | `SaveChanges` interceptor → outbox |
| Exception mapping | `IExceptionHandler` / Result → ProblemDetails |
| Caching | Decorators or explicit `HybridCache` in query handlers |

**Decorators** (with Scrutor's `services.Decorate<,>()`) or mediator pipeline behaviors wrap handlers with these concerns without touching handler code.

---

## 9. Architecture decision records (ADRs)

Write down important decisions (one Markdown file each in `docs/adr/`): context, decision, consequences. Future team members (and future you) will need to know *why* the system is shaped this way.

---

## Exercises

> **Worked solutions:** [solutions/22-architecture](solutions/22-architecture/README.md). Try each exercise yourself before you look.

1. **Refactor to Clean Architecture:** Take the Order API you've built so far and split it into Domain, Application, Infrastructure, and Api projects. Add an architecture test that fails if Domain references EF Core.
2. **Then try Vertical Slices:** Implement three more features (`ShipOrder`, `AddOrderNote`, `ListCustomerOrders`) as vertical slices in the Api project, using the domain model. Write a one-page comparison of the two styles from your experience.
3. **Rich aggregate:** Make `Order` enforce: max 50 lines, single currency, can't modify after shipping, cancelling is idempotent. Unit test every rule without any database.
4. **Domain events → outbox:** Write a `SaveChanges` interceptor that collects domain events from tracked aggregates, writes them to the outbox table in the same transaction, and clears them.
5. **CQRS read side:** Implement an "order history" query with Dapper that joins 4 tables and returns exactly what a UI grid needs. Compare its SQL and speed against an EF `Include`-based version.
6. **Write an ADR** documenting why you chose your architecture for the capstone (Lesson 26).

## Check yourself

1. What does "dependencies point inward" mean in Clean Architecture? How does DI make it possible?
2. What problem does Vertical Slice Architecture solve, and what's its main risk?
3. What is an aggregate, and why should a transaction change only one?
4. Does CQRS require two databases? Explain.
5. Why start with a modular monolith instead of microservices? How do you keep the modules honest?

## Further reading

- Architecting modern web apps with ASP.NET Core and Azure (free e-book): https://learn.microsoft.com/dotnet/architecture/modern-web-apps-azure/
- .NET Microservices: Architecture for containerized apps (free e-book): https://learn.microsoft.com/dotnet/architecture/microservices/
- Jimmy Bogard, "Vertical Slice Architecture": https://www.jimmybogard.com/vertical-slice-architecture/
- *Domain-Driven Design Distilled*, Vaughn Vernon; *Implementing Domain-Driven Design*, Vaughn Vernon
- NetArchTest: https://github.com/BenMorris/NetArchTest
