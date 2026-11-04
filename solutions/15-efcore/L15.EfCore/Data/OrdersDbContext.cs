using L15.EfCore.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace L15.EfCore.Data;

public sealed class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderLine> OrderLines => Set<OrderLine>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrdersDbContext).Assembly);

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        builder.Properties<string>().HaveMaxLength(256);

        // SQLite has no decimal type, so EF can't translate SUM/ORDER BY on decimals there.
        // Storing them as REAL (double) makes those queries run in the database.
        // On SQL Server or PostgreSQL you'd use .HavePrecision(18, 2) instead.
        builder.Properties<decimal>().HaveConversion<double>();

        // Same story for DateTimeOffset on SQLite: store as a sortable number (Unix milliseconds).
        builder.Properties<DateTimeOffset>().HaveConversion<UnixMillisecondsConverter>();
    }
}

// Converts DateTimeOffset to UTC Unix milliseconds so SQLite can compare and sort it.
public sealed class UnixMillisecondsConverter()
    : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTimeOffset, long>(
        v => v.ToUnixTimeMilliseconds(),
        v => DateTimeOffset.FromUnixTimeMilliseconds(v));

// Lets "dotnet ef" create the context at design time (for migrations) without running Program.cs.
public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<OrdersDbContext>
{
    public OrdersDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<OrdersDbContext>().UseSqlite("Data Source=orders.db").Options);
}
