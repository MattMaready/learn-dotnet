# Lesson 15 solutions

These solutions use **SQLite**, so they run without Docker or SQL Server. The EF Core code is the same for any provider. Two SQLite-specific settings are explained in [OrdersDbContext.cs](L15.EfCore/Data/OrdersDbContext.cs): decimals and `DateTimeOffset` values are stored as numbers so SQLite can sort and sum them.

The `dotnet ef` tool is installed locally for this repo (see `dotnet-tools.json` in the `solutions` folder). Run `dotnet tool restore` once.

| Exercise | Where |
|---|---|
| 1. Persist the Todo API | [L15.TodoApi](L15.TodoApi): `DbContext`, migration, and endpoints that use EF directly. Run it and use [todos.http](L15.TodoApi/todos.http). |
| 2. Order model with Fluent configuration and Bogus seeding | [Model/Entities.cs](L15.EfCore/Model/Entities.cs), [Data/Configurations.cs](L15.EfCore/Data/Configurations.cs), [Data/Seeder.cs](L15.EfCore/Data/Seeder.cs) |
| 3. Query lab (each query is one SQL statement) | [Data/QueryLab.cs](L15.EfCore/Data/QueryLab.cs). Run `dotnet run --project L15.EfCore` to see results and SQL; add `-- --sql` to log every statement. |
| 4. N+1 hunt | `CustomerNamesNPlusOne` vs `CustomerNamesProjected` in QueryLab. Sample run: 201 statements / 44 ms vs 1 statement / 3 ms. |
| 5. Migration safety | [Data/Migrations](L15.EfCore/Data/Migrations). See the note below. |
| 6. Bulk update | `CancelStalePendingOrders` (one `UPDATE`) vs `CancelStalePendingOrdersTracked` (load, modify, save) |

## Exercise 5: what EF actually did with the rename

Renaming `Customer.Name` to `FullName` produced a `RenameColumn`. EF Core 10 detected the rename because nothing else about the column changed. But renaming the property **and** changing its max length in the same step produced `DropColumn` + `AddColumn`, which deletes every customer's name. So the lesson's advice stands: read every generated migration.

Generate a script a DBA can review:

```powershell
cd L15.EfCore
dotnet ef migrations script --idempotent -o migrate.sql
```

## Tests

[L15.EfCore.Tests](L15.EfCore.Tests) runs the real migrations against an in-memory SQLite database and uses a [command-counting interceptor](L15.EfCore/Data/CommandCounter.cs) to prove each query runs as a single SQL statement and that the N+1 version runs 21 for 20 rows.

## A gotcha found while writing these

EF can't sort by a property of a record that was created with a constructor inside `Select`. `TopCustomers` in QueryLab sorts on an anonymous type first, then builds the record. The comment there explains why.
