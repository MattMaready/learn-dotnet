# Lesson 26: capstone guidance

The capstone is meant to be designed and built by you, so there's no single "answer" here. Your design decisions, written down as ADRs, are part of the work.

What you do have is a working reference for nearly every milestone in the earlier solutions. When you're stuck, look at how they did it, then make your own decision.

## Where each milestone is demonstrated

| Capstone milestone | Reference solution |
|---|---|
| **1. Foundation** | |
| Solution layout, `Directory.Build.props`, CPM, `.editorconfig`, warnings as errors | The `solutions` root itself ([Lesson 10](../10-projects/README.md)) |
| SharedKernel: `Result<T>`, `Error`, `Unit` | [Contoso.SharedKernel](../10-projects/Contoso.SharedKernel) |
| `Money`, strongly typed IDs, `AggregateRoot<TId>`, an `Order` aggregate with invariants | [Lesson 22 Domain](../22-architecture/src/Contoso.Ordering.Domain) |
| Architecture tests | [Lesson 22 ArchitectureTests](../22-architecture/tests/Contoso.Ordering.ArchitectureTests) |
| **2. API and persistence** | |
| Minimal APIs, `TypedResults`, ProblemDetails, validation | [Lesson 13](../13-minimal-apis), [Lesson 14](../14-web-apis) |
| OpenAPI + UI; OpenAPI snapshot test | [Lesson 14](../14-web-apis), [Lesson 23](../23-integration-testing) |
| EF Core configurations, complex types, migrations, idempotent scripts | [Lesson 15](../15-efcore), [Lesson 16](../16-efcore-advanced), [Lesson 22 Infrastructure](../22-architecture/src/Contoso.Ordering.Infrastructure) |
| ETag concurrency, audit interceptor | [Lesson 16](../16-efcore-advanced) |
| Integration tests with Testcontainers + Respawn | [Lesson 23](../23-integration-testing) |
| **3. Security** | |
| JWT bearer, fallback policy, roles, resource-based authorization, IDOR tests | [Lesson 17](../17-auth), [Lesson 22 API](../22-architecture/src/Contoso.Ordering.Api), [Lesson 23](../23-integration-testing) |
| Tenant-style filtering for partners | Named query filters in [Lesson 16](../16-efcore-advanced) |
| Idempotency keys on `POST /orders` | Not shown. Store `(Idempotency-Key, customer) -> response` in a table with a unique index, and replay the stored response on a repeat. |
| **4. Distributed behavior** | |
| Inventory reacting to events, never overselling | [Lesson 20](../20-messaging) (reservation) + [Lesson 16](../16-efcore-advanced) (concurrency) |
| Outbox, idempotent consumers, payment saga with compensation | [Lesson 20](../20-messaging), [Lesson 22 interceptor](../22-architecture/src/Contoso.Ordering.Infrastructure/DomainEventsToOutboxInterceptor.cs) |
| Resilient typed client, `HybridCache` | [Lesson 19](../19-resilience) |
| Email worker | [Lesson 20](../20-messaging) |
| **5. Operability** | |
| Aspire AppHost, ServiceDefaults | [Lesson 25](../25-cloud-native) |
| Custom spans and business metrics, health checks | [Lesson 21](../21-observability) |
| Output caching, rate limiting, benchmarks, load tests | [Lesson 24](../24-performance) |
| Fast reporting (CQRS read side) | Dapper read model in [Lesson 22](../22-architecture), raw-SQL reports in [Lesson 16](../16-efcore-advanced) |
| Containers and CI | [Lesson 25](../25-cloud-native) |
| **Optional UI** | [Lesson 18](../18-blazor) |

## Getting started

```powershell
mkdir Contoso.Outfitters; cd Contoso.Outfitters
pwsh ..\10-projects\scaffold.ps1 -Name Contoso.Outfitters
```

Then copy in the root build files from the `solutions` folder (`Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`, `global.json`) and reshape `src/` into modules as described in the lesson.

## ADR template

Copy this to `docs/adr/NNNN-short-title.md` for each decision. [Lesson 22's ADR](../22-architecture/docs/adr/0001-clean-core-with-vertical-slices.md) is a worked example.

```markdown
# ADR NNNN: <decision in a few words>

- **Status:** Proposed | Accepted | Superseded by ADR XXXX
- **Date:** YYYY-MM-DD

## Context
What problem are we solving? What forces and constraints apply? What options did we consider?

## Decision
What we chose, stated plainly.

## Consequences
What gets easier, what gets harder, what risks we accept, and what would make us revisit this.
```
