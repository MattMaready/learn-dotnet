# Lesson 15: Entity Framework Core Fundamentals

**Goal:** Persist data with EF Core: model entities and relationships, manage schema with migrations, query efficiently with LINQ, and understand change tracking so your data access is correct and fast.

**Prerequisites:** Lesson 14
**Time:** about 5 hours

---

## 1. What EF Core is

EF Core is .NET's **ORM** (object-relational mapper). You work with C# objects and LINQ; EF Core generates SQL, materializes results into objects, and tracks changes to save them back.

Supported databases include SQL Server / Azure SQL, PostgreSQL (Npgsql), SQLite, MySQL, Oracle, Cosmos DB, and an in-memory provider (testing only, and not recommended even for that).

This lesson uses **SQL Server LocalDB** (installed with Visual Studio) or **PostgreSQL** in Docker. Both work identically from EF Core's point of view.

```powershell
dotnet add package Microsoft.EntityFrameworkCore.SqlServer      # or Npgsql.EntityFrameworkCore.PostgreSQL
dotnet add package Microsoft.EntityFrameworkCore.Design
dotnet tool install --global dotnet-ef
```

---

## 2. The model

```csharp
namespace Contoso.Orders.Domain;

public sealed class Customer
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();   // time-ordered GUIDs index well
    public required string Name { get; set; }
    public required string Email { get; set; }
    public List<Order> Orders { get; } = [];
}

public sealed class Order
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid CustomerId { get; set; }                  // foreign key
    public Customer Customer { get; set; } = null!;      // navigation (set by EF)
    public DateTimeOffset PlacedAt { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public List<OrderLine> Lines { get; } = [];
    public decimal Total => Lines.Sum(l => l.UnitPrice * l.Quantity);   // not mapped (computed)
}

public sealed class OrderLine
{
    public int Id { get; private set; }
    public Guid OrderId { get; set; }
    public required string Sku { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public enum OrderStatus { Pending, Paid, Shipped, Cancelled }
```

### The `DbContext`

```csharp
public sealed class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Apply all IEntityTypeConfiguration<T> classes in this assembly
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrdersDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        builder.Properties<decimal>().HavePrecision(18, 2);   // a sane default for every decimal
        builder.Properties<string>().HaveMaxLength(256);
    }
}
```

### Configuration with the Fluent API

Keep mapping out of your domain classes with `IEntityTypeConfiguration<T>`:

```csharp
internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> b)
    {
        b.ToTable("Orders");
        b.HasKey(o => o.Id);
        b.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);   // store enum as text
        b.Ignore(o => o.Total);

        b.HasOne(o => o.Customer)
         .WithMany(c => c.Orders)
         .HasForeignKey(o => o.CustomerId)
         .OnDelete(DeleteBehavior.Restrict);

        b.HasMany(o => o.Lines)
         .WithOne()
         .HasForeignKey(l => l.OrderId)
         .OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(o => new { o.CustomerId, o.PlacedAt });
    }
}

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> b)
    {
        b.Property(c => c.Name).HasMaxLength(200).IsRequired();
        b.Property(c => c.Email).HasMaxLength(320).IsRequired();
        b.HasIndex(c => c.Email).IsUnique();
    }
}
```

EF Core also follows **conventions**: a property named `Id` or `<Type>Id` is the key; `CustomerId` + `Customer` navigation forms a relationship; non-nullable reference types are required columns.

### Register it

```csharp
builder.Services.AddDbContext<OrdersDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Orders")));
```

`AddDbContext` registers the context as **scoped**: one per HTTP request. A `DbContext` is **not thread-safe**; never share one across concurrent operations.

---

## 3. Migrations

Migrations evolve the database schema alongside your model, as versioned C# files in source control.

```powershell
dotnet ef migrations add InitialCreate --project src/Contoso.Orders.Infrastructure --startup-project src/Contoso.Orders.Api
dotnet ef database update --project src/Contoso.Orders.Infrastructure --startup-project src/Contoso.Orders.Api
```

(Visual Studio: **Package Manager Console** with `Add-Migration InitialCreate` and `Update-Database`, or right-click the project > **Add > New EF Core migration** via Connected Services.)

Each migration has `Up` and `Down` methods. **Read every generated migration** before applying it; EF can't always tell a rename from a drop-and-add, which loses data. For example, EF Core 10 turns a simple property rename into `RenameColumn`, but rename the property **and** change its max length in the same step and you get `DropColumn` + `AddColumn` instead.

### Applying migrations in real environments

| Approach | Notes |
|---|---|
| `dotnet ef database update` | Fine on your machine |
| **SQL scripts**: `dotnet ef migrations script --idempotent -o migrate.sql` | DBA-reviewable, run by the pipeline. Common in enterprises. |
| **Migration bundles**: `dotnet ef migrations bundle` | A self-contained executable that applies migrations; good for CI/CD |
| `context.Database.Migrate()` at app startup | Simple, but risky with multiple instances starting at once. Avoid in production. |

### Seeding

```csharp
o.UseSqlServer(cs)
 .UseSeeding((ctx, _) => { /* insert reference data if missing */ })
 .UseAsyncSeeding(async (ctx, _, ct) => { /* async version */ });
```

For fixed reference data that belongs to the schema, use `b.HasData(...)` in configuration.

---

## 4. Querying

```csharp
// Filter, sort, page, project
var page = await db.Orders
    .Where(o => o.Status == OrderStatus.Paid && o.PlacedAt >= since)
    .OrderByDescending(o => o.PlacedAt)
    .Skip((pageNumber - 1) * pageSize)
    .Take(pageSize)
    .Select(o => new OrderSummaryDto(
        o.Id,
        o.Customer.Name,
        o.PlacedAt,
        o.Lines.Sum(l => l.UnitPrice * l.Quantity)))
    .ToListAsync(ct);

// Single entity
var order = await db.Orders.FindAsync([id], ct);                 // checks the change tracker first
var order2 = await db.Orders.SingleOrDefaultAsync(o => o.Id == id, ct);

// Aggregates
int count = await db.Orders.CountAsync(o => o.Status == OrderStatus.Pending, ct);
bool exists = await db.Customers.AnyAsync(c => c.Email == email, ct);
```

### See the SQL

Always look at the SQL your queries generate while learning:

```csharp
var sql = db.Orders.Where(o => o.Status == OrderStatus.Paid).ToQueryString();
```

Or log it: set `"Microsoft.EntityFrameworkCore.Database.Command": "Information"` in logging config. In Development, add `o.EnableSensitiveDataLogging()` to see parameter values (never in production).

### Projection is your best friend

`Select` into a DTO fetches **only the columns you need** and skips change tracking. For read endpoints, project; don't load entire entity graphs.

**Gotcha:** if you project into a record using its **constructor** (`new CustomerSpend(c.Id, c.Name, total)`) and *then* call `OrderBy(x => x.Total)` or `Where(x => ...)` on the result, EF can't translate it, because it can't see through the constructor. Sort and filter first (or project into an anonymous type or a class with `init` properties), and build the record last.

### Loading related data

```csharp
// Eager loading
var orders = await db.Orders
    .Include(o => o.Lines)
    .Include(o => o.Customer)
    .ToListAsync(ct);

// Filtered include
var withBigLines = await db.Orders.Include(o => o.Lines.Where(l => l.Quantity > 10)).ToListAsync(ct);

// Split queries: avoid "cartesian explosion" when including multiple collections
var split = await db.Orders.Include(o => o.Lines).AsSplitQuery().ToListAsync(ct);

// Explicit loading
await db.Entry(order).Collection(o => o.Lines).LoadAsync(ct);
```

**Lazy loading** (loading navigations automatically on access) exists but is off by default. Keep it off; it causes **N+1 query** problems that silently destroy performance.

### The N+1 problem

```csharp
// BAD: 1 query for orders + 1 query per order for its customer
foreach (var o in await db.Orders.ToListAsync())
    Console.WriteLine((await db.Customers.FindAsync(o.CustomerId))!.Name);

// GOOD: one query
var rows = await db.Orders.Select(o => new { o.Id, o.Customer.Name }).ToListAsync();
```

### Client vs. server evaluation

EF translates expression trees (Lesson 06) to SQL. If it can't translate something, it throws, rather than silently loading everything into memory:

```csharp
// Throws: EF can't translate a custom C# method to SQL
db.Customers.Where(c => MyHelper.IsVip(c)).ToList();
```

Rewrite using translatable expressions, or deliberately switch to in-memory **after** filtering in the database.

---

## 5. Change tracking and saving

A `DbContext` is a **unit of work**: it tracks entities you load and turns your changes into INSERT/UPDATE/DELETE statements on `SaveChangesAsync`, all in one transaction.

```csharp
// Create
var customer = new Customer { Name = "Ada", Email = "ada@example.com" };
db.Customers.Add(customer);

// Update: just change a tracked entity
var order = await db.Orders.Include(o => o.Lines).SingleAsync(o => o.Id == id, ct);
order.Status = OrderStatus.Shipped;
order.Lines.Add(new OrderLine { Sku = "GIFT-WRAP", Quantity = 1, UnitPrice = 3m });

// Delete
db.Orders.Remove(order);

// One call saves everything, in a transaction
await db.SaveChangesAsync(ct);
```

Entity states: `Added`, `Unchanged`, `Modified`, `Deleted`, `Detached`. Inspect them with `db.ChangeTracker.DebugView.LongView` in the debugger.

### No-tracking queries

For read-only queries, skip tracking (faster, less memory):

```csharp
var list = await db.Products.AsNoTracking().Where(...).ToListAsync(ct);
```

Projections into DTOs are never tracked.

### Bulk updates and deletes

Update or delete many rows in a single SQL statement without loading them:

```csharp
await db.Orders
    .Where(o => o.Status == OrderStatus.Pending && o.PlacedAt < cutoff)
    .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Cancelled), ct);

await db.AuditLogs.Where(a => a.CreatedAt < oneYearAgo).ExecuteDeleteAsync(ct);
```

These bypass the change tracker, so tracked entities in memory won't reflect the change.

---

## 6. Repositories: do you need them?

`DbContext` is already a unit of work and `DbSet<T>` is already a repository. Options:

1. **Use `DbContext` directly** in application handlers. Simplest; test with a real database (Lesson 23). Common in vertical-slice architectures.
2. **Aggregate-specific repositories** (`IOrderRepository` with `GetAsync`, `Add`, and domain-meaningful queries). Keeps the domain/application layer free of EF. Common in Clean Architecture/DDD.

Avoid the **generic repository** (`IRepository<T>` with `GetAll()`, `Find(Expression<...>)`): it adds a layer while leaking `IQueryable` or hiding EF features you need. Lesson 22 revisits this choice.

---

## 7. New in EF Core 10 (highlights)

- **`LeftJoin` / `RightJoin`** LINQ operators translate directly to SQL joins.
- **Named query filters**: multiple global filters per entity that you can disable individually (Lesson 16).
- **Complex types** improvements, including mapping to JSON columns, and better JSON support for SQL Server's native `json` type.
- **Vector search** support for SQL Server/Azure SQL (for AI scenarios).
- `ExecuteUpdateAsync` accepts regular (non-expression) lambdas, making dynamic updates easier.

> **Coming from Java:** `DbContext` ≈ JPA `EntityManager` / Hibernate `Session`; migrations ≈ Flyway/Liquibase but generated from the model; LINQ ≈ Criteria API/JPQL but type-safe.
>
> **Coming from Node:** EF Core ≈ Prisma / TypeORM. Migrations ≈ Prisma migrate.
>
> **Coming from Python:** `DbContext` ≈ SQLAlchemy `Session`; migrations ≈ Alembic; Django ORM users will find `Include` ≈ `select_related`/`prefetch_related`.

---

## Exercises

> **Worked solutions:** [solutions/15-efcore](solutions/15-efcore/README.md). Try each exercise yourself before you look.

1. **Persist the Todo API:** Replace the in-memory `ITodoStore` from Lesson 13 with EF Core + SQL Server LocalDB (or PostgreSQL in Docker: `docker run -e POSTGRES_PASSWORD=dev -p 5432:5432 -d postgres:17`). Create and apply migrations.
2. **Order model:** Implement the `Customer`/`Order`/`OrderLine` model above with Fluent configurations. Seed 1,000 customers and 20,000 orders using Bogus.
3. **Query lab:** With SQL logging on, write queries for: top 10 customers by total spend in the last 90 days; orders with more than 5 lines; customers with no orders. Check that each runs as **one** SQL statement. Print `ToQueryString()` for each.
4. **N+1 hunt:** Write a deliberately N+1 loop, count the SQL statements in the log, then fix it with projection. Measure the time difference with `Stopwatch`.
5. **Migration safety:** Rename `Customer.Name` to `FullName`. Look at the generated migration: did EF drop and re-create the column? Edit it to use `RenameColumn` instead. Generate an idempotent SQL script.
6. **Bulk:** Cancel all pending orders older than 30 days with `ExecuteUpdateAsync`. Compare the SQL with the load-modify-save approach.

## Check yourself

1. Why is `DbContext` registered as scoped, and why must it not be shared across threads?
2. What are the trade-offs of applying migrations at app startup?
3. Why is projecting with `Select` usually better than `Include` for read endpoints?
4. What is the N+1 problem and how do you detect it?
5. What does `SaveChangesAsync` do, and what does `AsNoTracking` change?

## Further reading

- EF Core overview: https://learn.microsoft.com/ef/core/
- Efficient querying: https://learn.microsoft.com/ef/core/performance/efficient-querying
- Migrations in team environments: https://learn.microsoft.com/ef/core/managing-schemas/migrations/teams
- What's new in EF Core 10: https://learn.microsoft.com/ef/core/what-is-new/ef-core-10.0/whatsnew
