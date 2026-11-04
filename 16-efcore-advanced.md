# Lesson 16: Entity Framework Core Advanced

**Goal:** Handle the data access problems that show up in real enterprise systems: concurrency conflicts, transactions, auditing, multi-tenancy, soft delete, rich domain mapping, raw SQL, and performance tuning.

**Prerequisites:** Lesson 15
**Time:** about 5 hours

---

## 1. Optimistic concurrency

Two users load the same order, both edit it, both save. Without protection, the second save silently overwrites the first ("last write wins"). **Optimistic concurrency** detects this.

```csharp
public sealed class Product
{
    public Guid Id { get; private set; }
    public required string Name { get; set; }
    public decimal Price { get; set; }
    public byte[] RowVersion { get; private set; } = [];   // SQL Server rowversion
}

// Configuration
b.Property(p => p.RowVersion).IsRowVersion();
// PostgreSQL alternative: b.Property<uint>("xmin").IsRowVersion();  (Npgsql maps the system column)
```

EF adds `WHERE RowVersion = @original` to UPDATE/DELETE statements. If no row matches, it throws `DbUpdateConcurrencyException`.

```csharp
try
{
    await db.SaveChangesAsync(ct);
}
catch (DbUpdateConcurrencyException ex)
{
    var entry = ex.Entries.Single();
    var databaseValues = await entry.GetDatabaseValuesAsync(ct);
    if (databaseValues is null) return TypedResults.NotFound();   // deleted by someone else
    return TypedResults.Problem("The product was modified by another user. Reload and retry.",
        statusCode: StatusCodes.Status409Conflict);
}
```

### Concurrency over HTTP with ETags

1. `GET /products/{id}` returns `ETag: "<base64 rowversion>"`.
2. Client sends `PUT` with `If-Match: "<etag>"`.
3. Server sets the original value before saving:
   ```csharp
   db.Entry(product).Property(p => p.RowVersion).OriginalValue = Convert.FromBase64String(etag);
   ```
4. Conflict → `412 Precondition Failed`.

---

## 2. Transactions

`SaveChangesAsync` is already atomic. You need explicit transactions only when spanning **multiple** `SaveChanges` calls or mixing EF with raw SQL:

```csharp
await using var tx = await db.Database.BeginTransactionAsync(ct);
try
{
    db.Orders.Add(order);
    await db.SaveChangesAsync(ct);

    await db.Database.ExecuteSqlAsync($"UPDATE Inventory SET Reserved = Reserved + {qty} WHERE Sku = {sku}", ct);

    await tx.CommitAsync(ct);
}
catch
{
    await tx.RollbackAsync(ct);
    throw;
}
```

**Distributed transactions across services/databases don't scale and are often unavailable in the cloud.** Use the **outbox pattern** and eventual consistency instead (Lesson 20).

### Connection resiliency

Cloud databases have transient failures. Enable retries:

```csharp
o.UseSqlServer(cs, sql => sql.EnableRetryOnFailure(maxRetryCount: 5));
```

With retries enabled, wrap manual transactions in an execution strategy so the whole unit retries together:

```csharp
var strategy = db.Database.CreateExecutionStrategy();
await strategy.ExecuteAsync(async () =>
{
    await using var tx = await db.Database.BeginTransactionAsync(ct);
    // ...
    await tx.CommitAsync(ct);
});
```

---

## 3. Global query filters: soft delete and multi-tenancy

```csharp
public interface ISoftDelete { bool IsDeleted { get; set; } DateTimeOffset? DeletedAt { get; set; } }
public interface ITenantOwned { string TenantId { get; } }

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenant)
    : DbContext(options)
{
    public DbSet<Invoice> Invoices => Set<Invoice>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        // EF Core 10: named filters can be disabled individually
        mb.Entity<Invoice>()
          .HasQueryFilter("SoftDelete", i => !i.IsDeleted)
          .HasQueryFilter("Tenant", i => i.TenantId == tenant.TenantId);
    }
}

// Normal queries automatically apply both filters
var mine = await db.Invoices.ToListAsync(ct);

// Admin "recycle bin": ignore only the soft-delete filter, keep tenant isolation
var deleted = await db.Invoices.IgnoreQueryFilters(["SoftDelete"]).Where(i => i.IsDeleted).ToListAsync(ct);
```

`ITenantContext` is a scoped service that resolves the tenant from the request (claim, header, or host name).

**Security note:** query filters are a convenience, not a security boundary on their own. `ExecuteSqlRaw` and `IgnoreQueryFilters()` bypass them. For strict isolation consider separate schemas/databases per tenant, or database row-level security in addition.

---

## 4. Interceptors and `SaveChanges` hooks: auditing

Interceptors let you run code around EF operations. A common use is filling audit fields automatically:

```csharp
public interface IAuditable
{
    DateTimeOffset CreatedAt { get; set; }
    string? CreatedBy { get; set; }
    DateTimeOffset? ModifiedAt { get; set; }
    string? ModifiedBy { get; set; }
}

public sealed class AuditInterceptor(TimeProvider time, ICurrentUser user) : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
    {
        var now = time.GetUtcNow();
        foreach (var entry in eventData.Context!.ChangeTracker.Entries<IAuditable>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.CreatedBy = user.Id;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.ModifiedAt = now;
                entry.Entity.ModifiedBy = user.Id;
            }
        }

        // Soft delete: convert deletes into updates
        foreach (var entry in eventData.Context.ChangeTracker.Entries<ISoftDelete>()
                     .Where(e => e.State == EntityState.Deleted))
        {
            entry.State = EntityState.Modified;
            entry.Entity.IsDeleted = true;
            entry.Entity.DeletedAt = now;
        }

        return base.SavingChangesAsync(eventData, result, ct);
    }
}

builder.Services.AddScoped<AuditInterceptor>();
builder.Services.AddDbContext<AppDbContext>((sp, o) =>
    o.UseSqlServer(cs).AddInterceptors(sp.GetRequiredService<AuditInterceptor>()));
```

For full history of every change, SQL Server **temporal tables** are supported directly: `b.ToTable("Orders", t => t.IsTemporal());` and query with `.TemporalAsOf(pointInTime)`.

---

## 5. Mapping a rich domain model

In DDD (Lesson 22), entities protect their invariants: private setters, private collections, constructors that enforce rules. EF Core supports this well.

```csharp
public sealed class Order
{
    private readonly List<OrderLine> _lines = [];

    private Order() { }   // for EF

    public Order(Guid customerId, ShippingAddress address)
    {
        Id = Guid.CreateVersion7();
        CustomerId = customerId;
        ShippingAddress = address;
        Status = OrderStatus.Draft;
    }

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public OrderStatus Status { get; private set; }
    public ShippingAddress ShippingAddress { get; private set; } = null!;
    public IReadOnlyList<OrderLine> Lines => _lines;

    public void AddLine(string sku, int qty, Money price)
    {
        if (Status != OrderStatus.Draft) throw new DomainException("order.locked", "Order can no longer be changed");
        _lines.Add(new OrderLine(sku, qty, price));
    }
}

// Value objects as complex types (no identity, stored in the owner's table)
public sealed record ShippingAddress(string Street, string City, string PostalCode, string Country);
public sealed record Money(decimal Amount, string Currency);
```

Configuration:

```csharp
b.ComplexProperty(o => o.ShippingAddress);                     // columns ShippingAddress_Street, ...
b.Navigation(o => o.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);  // uses _lines

// In OrderLine config:
b.ComplexProperty(l => l.Price);

// Or store a value object as JSON:
b.ComplexProperty(o => o.ShippingAddress, c => c.ToJson());
```

**Strongly typed IDs** prevent mixing up `Guid`s (passing a `CustomerId` where an `OrderId` is expected):

```csharp
public readonly record struct OrderId(Guid Value);
b.Property(o => o.Id).HasConversion(id => id.Value, value => new OrderId(value));
```

---

## 6. Raw SQL and Dapper

Sometimes hand-written SQL is the right tool: complex reporting, CTEs, window functions, hints.

```csharp
// Interpolated strings are converted to parameters automatically (safe from SQL injection)
var top = await db.Database
    .SqlQuery<CustomerSpend>($"""
        SELECT c.Id, c.Name, SUM(l.UnitPrice * l.Quantity) AS Total
        FROM Customers c
        JOIN Orders o ON o.CustomerId = c.Id
        JOIN OrderLines l ON l.OrderId = o.Id
        WHERE o.PlacedAt >= {since}
        GROUP BY c.Id, c.Name
        """)
    .OrderByDescending(x => x.Total)   // can compose LINQ on top
    .Take(10)
    .ToListAsync(ct);

public sealed record CustomerSpend(Guid Id, string Name, decimal Total);
```

**Never** build SQL by concatenating user input. `FromSqlRaw`/`ExecuteSqlRaw` with string concatenation is an injection hole; the interpolated variants (`SqlQuery`, `FromSql`, `ExecuteSql`) are safe.

**Dapper** is a popular micro-ORM: you write SQL, it maps results to objects. Fast and simple. Many teams use **EF Core for writes** (change tracking, migrations, invariants) and **Dapper or raw SQL for complex reads** (a lightweight form of CQRS, Lesson 22).

```csharp
await using var conn = new SqlConnection(cs);
var rows = await conn.QueryAsync<CustomerSpend>(
    "SELECT ... WHERE o.PlacedAt >= @since", new { since });
```

---

## 7. Performance toolbox

| Technique | When |
|---|---|
| `AsNoTracking()` / projections | All read-only queries |
| `AsSplitQuery()` | Including multiple collections |
| Indexes (`HasIndex`) | Every foreign key and frequent filter/sort column. Check execution plans. |
| `ExecuteUpdateAsync` / `ExecuteDeleteAsync` | Set-based changes |
| **DbContext pooling**: `AddDbContextPool<T>` | High-throughput APIs; reuses context instances |
| **Compiled queries**: `EF.CompileAsyncQuery(...)` | Very hot queries |
| **Compiled models**: `dotnet ef dbcontext optimize` | Large models; faster startup; required for AOT |
| Batching | Automatic: EF batches multiple inserts/updates in one round trip |
| Keyset pagination | Deep paging: `WHERE (PlacedAt, Id) < (@lastDate, @lastId)` instead of `Skip(100000)` |
| Avoid huge `Include` graphs | Load what the use case needs |

Use **SQL Server Profiler / Extended Events**, `pg_stat_statements`, or **OpenTelemetry tracing** (Lesson 21) to find slow queries in production.

---

## 8. Testing data access

- **Don't** use the EF in-memory provider for tests; it doesn't behave like a relational database (no transactions, no constraints, different query semantics).
- **SQLite in-memory** is closer, but SQL dialect differences still bite.
- **Best:** run the real database engine in a container with **Testcontainers** (Lesson 23).

> **Coming from Hibernate/JPA:** `RowVersion` ≈ `@Version`; global query filters ≈ Hibernate `@Filter`; interceptors ≈ entity listeners; complex types ≈ `@Embeddable`.

---

## Exercises

> **Worked solutions:** [solutions/16-efcore-advanced](solutions/16-efcore-advanced/README.md). Try each exercise yourself before you look.

1. **Concurrency end to end:** Add `RowVersion` to `Product`. Implement `GET` returning an `ETag` and `PUT` requiring `If-Match`. Write an `.http` script that demonstrates a `412`.
2. **Audit + soft delete:** Implement the `AuditInterceptor`. Prove with a test that deleting an `Invoice` sets `IsDeleted` instead of removing the row, and that normal queries no longer return it.
3. **Multi-tenancy:** Resolve `TenantId` from an `X-Tenant-Id` header into a scoped `ITenantContext`. Show that tenant A can't see tenant B's invoices. Then write a test that tries to bypass it and think about where else you'd need protection.
4. **Rich domain:** Convert the `Order` from Lesson 15 into the encapsulated version with `ShippingAddress` and `Money` complex types and a private `_lines` field. Make sure migrations and queries still work.
5. **Reporting query:** Write a monthly revenue report (by month and currency) using `SqlQuery<T>` with a CTE, and the same with Dapper. Compare the code.
6. **Pagination:** Seed 1 million orders. Compare `Skip(900_000).Take(50)` with keyset pagination. Look at both execution plans.

## Check yourself

1. How does optimistic concurrency work in EF Core, and what HTTP status codes map to a conflict?
2. When do you need an explicit transaction, and why wrap it in an execution strategy?
3. Why are global query filters not a complete multi-tenant security solution?
4. How does EF Core map a private collection field and value objects?
5. Why is `FromSqlRaw("... WHERE Name = '" + name + "'")` dangerous, and what's the safe alternative?

## Further reading

- Concurrency conflicts: https://learn.microsoft.com/ef/core/saving/concurrency
- Global query filters: https://learn.microsoft.com/ef/core/querying/filters
- Interceptors: https://learn.microsoft.com/ef/core/logging-events-diagnostics/interceptors
- Complex types: https://learn.microsoft.com/ef/core/modeling/complex-types
- Performance: https://learn.microsoft.com/ef/core/performance/
