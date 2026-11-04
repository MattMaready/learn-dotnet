# Lesson 16 solutions

Run with `dotnet run --project L16.Advanced`. It creates a SQLite database, seeds 2,000 orders, and listens on `http://localhost:5016`. [advanced.http](L16.Advanced/advanced.http) walks through every exercise.

| Exercise | Where |
|---|---|
| 1. Concurrency with ETag / If-Match / 412 | `Product.Version` in [Entities.cs](L16.Advanced/Domain/Entities.cs), configured as a concurrency token in [AppDbContext.cs](L16.Advanced/Data/AppDbContext.cs); endpoints in [Endpoints.cs](L16.Advanced/Endpoints.cs). SQLite has no `rowversion`, so the context sets a new `Guid` on every save. On SQL Server you'd use `IsRowVersion()`. |
| 2. Audit + soft delete | [AuditInterceptor.cs](L16.Advanced/Data/AuditInterceptor.cs) |
| 3. Multi-tenancy | Named query filters (EF Core 10) in [AppDbContext.cs](L16.Advanced/Data/AppDbContext.cs); tenant from a header in [RequestContext.cs](L16.Advanced/Data/RequestContext.cs). The recycle-bin endpoint turns off only the soft-delete filter, so tenant isolation still holds (a test checks this). |
| 4. Rich domain model | `Order` with a private `_lines` field and `Money`/`ShippingAddress` as complex types in [Entities.cs](L16.Advanced/Domain/Entities.cs) |
| 5. Reporting with a CTE: `SqlQuery<T>` and Dapper | [Reports.cs](L16.Advanced/Data/Reports.cs). A test checks both give identical results. |
| 6. Keyset vs offset pagination | `OrdersAfter` vs `OrdersOffset` in [Reports.cs](L16.Advanced/Data/Reports.cs) |

## About exercise 3's "where else would you need protection?"

The header-based tenant here is for demonstration only. In a real system:
- The tenant must come from the authenticated user's token (Lesson 17), never from a header the caller controls.
- Raw SQL (`SqlQuery`, Dapper) skips query filters. The report in this lesson isn't tenant-scoped for that reason; a real one must add `WHERE TenantId = @tenant` itself.
- Consider database-level row-level security as a second line of defense.

## About exercise 6

With 2,000 rows the difference is invisible. To see it, change the seed count in `Program.cs` to 1,000,000, then compare `OrdersOffset(db, 900_000, 50)` with walking to the same page using cursors. Offset reads and discards 900,000 rows; keyset uses the `(PlacedAt, Id)` index to jump straight there.
