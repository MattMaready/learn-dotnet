# Lesson 26: Capstone: An Enterprise Order Management System

**Goal:** Pull everything together by designing, building, testing, and deploying a realistic system on your own. This is where knowledge turns into skill. Expect it to take several weeks of part-time work; that's normal and intended.

**Prerequisites:** Lessons 01–25

---

> **Reference material:** [solutions/26-capstone](solutions/26-capstone/README.md) maps each milestone below to the earlier solutions that demonstrate it, and includes an ADR template.

## 1. The scenario

**Contoso Outfitters** sells outdoor gear online and through partner retailers. Build their order management platform.

### Business requirements

**Catalog**
- Staff manage products (SKU, name, description, price, currency, category, active/inactive).
- Customers browse and search active products with paging, filtering, and sorting.
- Price changes are audited (who, when, old/new).

**Customers and identity**
- Customers sign in via an identity provider (Entra External ID, Keycloak, or ASP.NET Core Identity with passkeys).
- Staff roles: `CatalogManager`, `OrderAdmin`, `Support`.
- Partner retailers call the API with machine credentials (OAuth2 client credentials) and can only see their own orders.

**Ordering**
- Customers place orders with multiple lines. An order must have 1–50 lines and a single currency.
- Placing an order reserves stock (Inventory module) and charges payment (fake gateway that can be configured to decline or time out).
- If payment fails, the stock reservation is released (compensation).
- Customers can cancel orders until they ship. Cancellation is idempotent.
- Order status: `Placed → Paid → Shipped → Delivered`, or `Cancelled` / `PaymentFailed`.
- Duplicate submissions with the same `Idempotency-Key` must not create duplicate orders.

**Inventory**
- Tracks available and reserved quantity per SKU.
- Reacts to `OrderPlaced` / `OrderCancelled` / `PaymentFailed` events.
- Never oversells, even under concurrent orders for the last item.

**Notifications**
- Customers receive an email on order confirmation and shipment (log to console or use a local SMTP catcher like Mailpit/smtp4dev).

**Reporting**
- `OrderAdmin` can see a daily sales report (revenue by day, currency, and category) for any date range up to 1 year, returned within 1 second for 1 million orders.

### Non-functional requirements

| Area | Requirement |
|---|---|
| Performance | p95 < 200 ms for catalog reads and order placement at 200 req/s on a laptop |
| Reliability | No lost events (outbox); consumers idempotent; resilience on all outgoing calls |
| Security | Auth by default; resource-based authorization; no IDOR; rate limiting on public endpoints; secrets never in source |
| Observability | Traces across all services/modules, business metrics, health checks, structured logs |
| Quality | Domain unit tests, API integration tests with real DB and broker, architecture tests, OpenAPI snapshot test |
| Delivery | One-command local run (Aspire); CI on every PR; container images; automated migrations |

---

## 2. Suggested architecture

Build a **modular monolith** first (Lesson 22), with the option to extract the Inventory module into its own service as a stretch goal.

```
Contoso.Outfitters/
├─ Contoso.Outfitters.slnx
├─ Directory.Build.props · Directory.Packages.props · .editorconfig · global.json
├─ docs/
│  └─ adr/                               # your architecture decision records
├─ src/
│  ├─ Contoso.AppHost/                   # Aspire orchestration
│  ├─ Contoso.ServiceDefaults/
│  ├─ Contoso.Host.Api/                  # composes modules; auth, middleware, OpenAPI
│  ├─ Contoso.Host.Worker/               # outbox relay, scheduled jobs, consumers
│  ├─ Contoso.SharedKernel/              # Result, Error, AggregateRoot, Money, strongly typed IDs
│  └─ Modules/
│     ├─ Catalog/      (Domain · Application/Features · Infrastructure · Contracts)
│     ├─ Ordering/     (Domain · Application/Features · Infrastructure · Contracts)
│     ├─ Inventory/    (Domain · Application/Features · Infrastructure · Contracts)
│     └─ Notifications/
├─ tests/
│  ├─ Modules.*.Domain.Tests/
│  ├─ Contoso.Host.Api.IntegrationTests/
│  ├─ Contoso.ArchitectureTests/
│  └─ Contoso.EndToEndTests/             # Aspire.Hosting.Testing
└─ .github/workflows/ci.yml
```

Key decisions to make and record as ADRs:
1. Modular monolith vs. microservices
2. Clean Architecture layers vs. vertical slices inside each module (or both)
3. Result pattern vs. exceptions for business errors
4. Mediator library vs. plain handlers
5. Message bus library (MassTransit v8, Wolverine, raw RabbitMQ client) and outbox approach
6. Database: one database with a schema per module, or separate databases
7. Identity provider

---

## 3. Milestones

Work in vertical increments. Each milestone should end with green tests and a working system.

### Milestone 1: Foundation (Lessons 01–12)
- [ ] Solution layout, `Directory.Build.props`, CPM, `.editorconfig`, analyzers, `TreatWarningsAsErrors`
- [ ] SharedKernel: `Result<T>`, `Error`, `Money`, `AggregateRoot<TId>`, strongly typed IDs
- [ ] Ordering domain: `Order` aggregate with all invariants, fully unit tested (no database)
- [ ] Catalog domain: `Product` aggregate with price-change domain events
- [ ] Architecture tests enforcing module and layer boundaries

### Milestone 2: API and persistence (Lessons 13–16)
- [ ] Minimal API endpoints organized per feature, `TypedResults`, ProblemDetails, validation
- [ ] OpenAPI with Scalar/Swagger UI; OpenAPI snapshot test
- [ ] EF Core per module (schema per module), Fluent configurations, complex types for `Money`/`Address`
- [ ] Migrations; idempotent script generation
- [ ] Optimistic concurrency with ETags on product updates
- [ ] Audit interceptor for price changes
- [ ] Integration tests with Testcontainers + Respawn for every endpoint

### Milestone 3: Security (Lesson 17)
- [ ] JWT bearer for API clients, fallback policy requiring authentication
- [ ] Policies for staff roles; resource-based authorization for orders
- [ ] Partner clients restricted to their own orders (tenant-style filtering)
- [ ] Idempotency-Key support on `POST /orders`
- [ ] Tests for 401, 403, and IDOR scenarios

### Milestone 4: Distributed behavior (Lessons 19–20)
- [ ] Inventory module consumes events; stock reservation without overselling (concurrency test with 50 parallel orders for 10 items)
- [ ] Transactional outbox for all integration events; idempotent consumers (inbox)
- [ ] Payment saga with compensation on failure
- [ ] Fake payment gateway behind a typed `HttpClient` with the standard resilience handler
- [ ] `HybridCache` for catalog reads with invalidation
- [ ] Email notifications via a background worker

### Milestone 5: Operability (Lessons 21, 24, 25)
- [ ] Aspire AppHost running everything; ServiceDefaults with OTel and health checks
- [ ] Custom `ActivitySource` spans and business metrics (orders placed, payment failures, stock-outs)
- [ ] Output caching and rate limiting where appropriate
- [ ] Sales report meeting the 1-second requirement on 1 million seeded orders (CQRS read path, indexes)
- [ ] Load test results documented (k6 or NBomber)
- [ ] Containers built with `dotnet publish /t:PublishContainer`, chiseled and non-root
- [ ] GitHub Actions CI: format, build, unit + integration tests, vulnerability scan, image publish
- [ ] End-to-end test with `Aspire.Hosting.Testing`

### Optional UI (Lesson 18)
- [ ] Blazor Web App for staff: product management, order search, and the sales report
- [ ] Or a customer storefront in Blazor or your preferred JS framework against the API

### Stretch goals
- [ ] Extract Inventory into a separate service with its own database; nothing else should need to change except configuration and the AppHost
- [ ] Deploy to Azure Container Apps with managed identity and Key Vault
- [ ] Add API versioning and ship a v2 endpoint without breaking v1 clients
- [ ] Event-source the Order aggregate with Marten (PostgreSQL)
- [ ] Native AOT for a small, read-only pricing service
- [ ] Feature flag a new checkout rule and roll it out to 10% of customers

---

## 4. Self-review rubric

When you think you're done, review your work against this rubric honestly. Better still, ask an experienced .NET developer to review it.

| Area | Novice | Proficient | Expert |
|---|---|---|---|
| **C# idioms** | Works but verbose; nulls everywhere | Modern C#, NRT clean, records and pattern matching where natural | Types make invalid states unrepresentable; clear, small APIs |
| **Domain** | Anemic entities with public setters | Aggregates enforce invariants | Ubiquitous language; boundaries match the business; events model real facts |
| **API** | Exposes entities; inconsistent errors | DTOs, ProblemDetails, validation, OpenAPI | Idempotency, concurrency, versioning, paging done right |
| **Data** | N+1 queries; tracking everything | Projections, indexes, migrations reviewed | Query plans checked; concurrency safe; CQRS where it pays |
| **Async** | `.Result` somewhere; no cancellation | Async all the way; tokens passed | Bounded concurrency; back-pressure; no shared mutable state |
| **Security** | Auth on some endpoints | Fallback policy; policies; no secrets in source | Resource-based authz; threat-modeled; rate limits; least privilege |
| **Reliability** | Dual writes; no retries | Outbox; resilience handlers | Idempotent everything; sagas; failure tested deliberately |
| **Testing** | A few unit tests | Unit + integration with real DB | Fast, deterministic suite; contract and architecture tests; mutation-tested domain |
| **Observability** | `Console.WriteLine` | OTel logs/traces/metrics; health checks | SLOs; business dashboards; one trace explains any request |
| **Delivery** | Runs on my machine | CI, containers, Aspire | Automated, reversible deployments; IaC; backward-compatible migrations |

---

## 5. Where to go next

You now have the foundation of a senior .NET engineer. Keep growing by:

- **Reading source code**: ASP.NET Core (https://github.com/dotnet/aspnetcore), EF Core, and the eShop reference app (https://github.com/dotnet/eShop), which is a full Aspire-based microservices reference solution worth studying in depth.
- **Following the platform**: the .NET Blog (https://devblogs.microsoft.com/dotnet/), .NET Conf each November, the ASP.NET Community Standup, and Stephen Toub's yearly performance deep dives.
- **Books**:
  - *C# in Depth*, Jon Skeet (language mastery)
  - *ASP.NET Core in Action*, Andrew Lock (framework mastery; also his blog, andrewlock.net)
  - *Concurrency in C# Cookbook*, Stephen Cleary
  - *Pro .NET Memory Management*, Konrad Kokosa
  - *Designing Data-Intensive Applications*, Martin Kleppmann (architecture beyond .NET)
  - *Implementing Domain-Driven Design*, Vaughn Vernon
- **Specializing**: cloud architecture (Azure Solutions Architect certification), AI integration (`Microsoft.Extensions.AI`, Semantic Kernel / Agent Framework, vector search), high-performance systems, or front-end with Blazor.
- **Contributing** to open source .NET projects. Many have "good first issue" labels, and code review from maintainers accelerates learning enormously.
- **Teaching**: write up what you learned in the capstone. Explaining a design decision is the best test of whether you understand it.

Congratulations on getting here, and good luck with the capstone.
