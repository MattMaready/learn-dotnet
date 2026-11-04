# ADR 0001: A clean domain core with vertical slices at the edge

- **Status:** Accepted
- **Date:** 2026-11-04

## Context

The Ordering service has real business rules (single currency, line limits, what can happen after shipping, idempotent cancellation) and a growing list of features. We want:

- business rules that are easy to find and test without a database;
- features that can be added without touching four projects each time;
- reads that are fast and shaped for the screen.

The options were classic Clean Architecture throughout, Vertical Slice Architecture throughout, or a mix.

## Decision

1. **The domain is a separate project with no outside dependencies.** Aggregates (`Order`) enforce their own invariants and raise domain events. This is enforced by architecture tests (`Contoso.Ordering.ArchitectureTests`).
2. **Use cases that coordinate several things** (placing and cancelling orders) live in the Application project and depend only on ports (`IOrderRepository`, `ICurrentCustomer`).
3. **Simple features are vertical slices** in the API project (`Features/Orders/*.cs`) and use `OrderingDbContext` directly. They still call aggregate methods for any rule; slices never contain business rules themselves.
4. **Reads are separate from writes (CQRS-lite).** Lists project directly with EF Core; the order history uses Dapper behind `IOrderHistoryQuery`. One database for both.
5. **Domain events go to an outbox table** in the same transaction (`DomainEventsToOutboxInterceptor`), to be published by a relay.

## Consequences

- **Good:** the rules are in one place and covered by fast unit tests. Adding a simple feature is one file. Reads don't pay for aggregate loading.
- **Bad:** two styles in one codebase need a clear guideline. Ours: if it only loads one aggregate, calls one method and saves, write a slice; if it coordinates several ports or aggregates, write an Application use case.
- **Risk:** slices could start duplicating logic. Code review watches for rules appearing outside the domain.
- **Later:** if Ordering needs independent deployment, the Application/Infrastructure boundary and the outbox make extracting it a contained change.
