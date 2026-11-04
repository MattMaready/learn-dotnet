# Lesson 22 solutions

A small but complete Ordering service that combines both architecture styles from the lesson:

```
src/
  Contoso.Ordering.Domain          Order aggregate, Money, strongly typed IDs, domain events. Depends on nothing.
  Contoso.Ordering.Application     Use cases (PlaceOrder, CancelOrder, GetOrder) and ports (interfaces).
  Contoso.Ordering.Infrastructure  EF Core mapping, repository, domain-events-to-outbox interceptor, Dapper read model.
  Contoso.Ordering.Api             Composition root, Clean Architecture endpoints, and vertical slices in Features/Orders.
tests/
  Contoso.Ordering.Domain.Tests        Every business rule, no database needed.
  Contoso.Ordering.ArchitectureTests   The dependency rule, enforced with NetArchTest.
docs/adr/                              Exercise 6.
```

`Result`, `Error` and `Unit` come from the `Contoso.SharedKernel` project built in Lesson 10.

Run the API with `dotnet run --project src/Contoso.Ordering.Api` (http://localhost:5022, SQLite by default) and use [ordering.http](src/Contoso.Ordering.Api/ordering.http). It gets a dev token first, as in Lesson 17.

| Exercise | Where |
|---|---|
| 1. Split into Clean Architecture projects + an architecture test | The four `src` projects; [LayerTests.cs](tests/Contoso.Ordering.ArchitectureTests/LayerTests.cs) |
| 2. `ShipOrder`, `AddOrderNote`, `ListCustomerOrders` as vertical slices | [Features/Orders](src/Contoso.Ordering.Api/Features/Orders). Compare with [CleanArchitectureEndpoints.cs](src/Contoso.Ordering.Api/Features/Orders/CleanArchitectureEndpoints.cs) + [UseCases.cs](src/Contoso.Ordering.Application/UseCases.cs). |
| 3. Rich aggregate: 50-line limit, single currency, locked after shipping, idempotent cancel | [Order.cs](src/Contoso.Ordering.Domain/Order.cs); tests in [OrderTests.cs](tests/Contoso.Ordering.Domain.Tests/OrderTests.cs) |
| 4. Domain events to the outbox | [DomainEventsToOutboxInterceptor.cs](src/Contoso.Ordering.Infrastructure/DomainEventsToOutboxInterceptor.cs). The Lesson 23 integration tests check the outbox rows. |
| 5. Dapper read side | [Repositories.cs](src/Contoso.Ordering.Infrastructure/Repositories.cs) (`DapperOrderHistoryQuery`), served at `GET /orders/history` |
| 6. Write an ADR | [docs/adr/0001-clean-core-with-vertical-slices.md](docs/adr/0001-clean-core-with-vertical-slices.md) |

## Comparing the two styles (exercise 2's write-up)

- **Placing an order** (Clean Architecture) touched four files in three projects: the endpoint, the request contract, the use case, and the repository port. Each piece is small and the use case is easy to unit test with a fake repository.
- **Shipping an order** (vertical slice) is one file: route, handler and data access together, about 25 lines. The rule ("only placed orders can ship") still lives in `Order.Ship`, so nothing is duplicated.
- **Takeaway:** slices are quicker to write and read for simple features. The Application layer earns its keep when a use case coordinates several things. Either way, keep the rules in the domain.

## Database providers

Infrastructure supports SQLite (default) and PostgreSQL (`Database:Provider=Postgres` plus `ConnectionStrings:Ordering`). Lesson 23 runs the same integration tests against both, and Lesson 25's Aspire AppHost runs it on PostgreSQL. Two small choices keep the hand-written Dapper SQL identical on both; they're explained in comments in `OrderingDbContext.cs` and `Repositories.cs`.
