using L16.Advanced.Domain;
using Microsoft.EntityFrameworkCore;

namespace L16.Advanced.Data;

public interface ITenantContext { string TenantId { get; } }
public interface ICurrentUser { string? Id { get; } }

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenant) : DbContext(options)
{
    public const string SoftDeleteFilter = "SoftDelete";
    public const string TenantFilter = "Tenant";

    public DbSet<Product> Products => Set<Product>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<Order> Orders => Set<Order>();

    // Query filters must reference a member of the context so EF re-reads it per query.
    private string CurrentTenantId => tenant.TenantId;

    protected override void OnModelCreating(ModelBuilder mb)
    {
        // Exercise 1: Version is the concurrency token: EF adds "WHERE Version = @original" to UPDATE/DELETE.
        mb.Entity<Product>(b =>
        {
            b.Property(p => p.Name).HasMaxLength(200);
            b.Property(p => p.Version).IsConcurrencyToken();
        });

        // Exercises 2 and 3: two NAMED filters (EF Core 10), so each can be switched off on its own.
        mb.Entity<Invoice>(b =>
        {
            b.Property(i => i.Number).HasMaxLength(30);
            b.Property(i => i.TenantId).HasMaxLength(50);
            b.HasIndex(i => new { i.TenantId, i.Number }).IsUnique();
            b.HasQueryFilter(SoftDeleteFilter, i => !i.IsDeleted);
            b.HasQueryFilter(TenantFilter, i => i.TenantId == CurrentTenantId);
        });

        // Exercise 4: value objects as complex types (columns in the owner's table, no identity),
        // and the private _lines field used for the Lines collection.
        mb.Entity<Order>(b =>
        {
            b.ComplexProperty(o => o.ShippingAddress);
            b.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
            b.HasMany(o => o.Lines).WithOne().HasForeignKey("OrderId").OnDelete(DeleteBehavior.Cascade);
            b.Navigation(o => o.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
            b.HasIndex(o => new { o.PlacedAt, o.Id });   // supports keyset pagination (exercise 6)
        });
        mb.Entity<OrderLine>(b => b.ComplexProperty(l => l.Price));
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        builder.Properties<string>().HaveMaxLength(256);
        builder.Properties<decimal>().HaveConversion<double>();                                   // see Lesson 15: SQLite
        builder.Properties<DateTimeOffset>().HaveConversion<UnixMillisecondsConverter>();
    }

    // Exercise 1: a new Version on every update, so concurrent writers conflict.
    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<Product>().Where(e => e.State == EntityState.Modified))
            entry.Entity.Version = Guid.NewGuid();
        return base.SaveChangesAsync(cancellationToken);
    }
}

public sealed class UnixMillisecondsConverter()
    : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTimeOffset, long>(
        v => v.ToUnixTimeMilliseconds(), v => DateTimeOffset.FromUnixTimeMilliseconds(v));
