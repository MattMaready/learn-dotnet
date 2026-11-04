using Contoso.Ordering.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Contoso.Ordering.Infrastructure;

public sealed class OutboxMessage
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Type { get; init; }
    public required string Payload { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
    public DateTimeOffset? ProcessedAt { get; set; }
}

public sealed class OrderingDbContext(DbContextOptions<OrderingDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.Entity<Order>(b =>
        {
            b.ToTable("Orders");
            b.HasKey(o => o.Id);
            b.Property(o => o.Id).HasConversion(id => id.Value, v => new OrderId(v));
            b.Property(o => o.CustomerId).HasConversion(id => id.Value, v => new CustomerId(v));
            b.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
            b.Property(o => o.CancellationReason).HasMaxLength(500);
            b.ComplexProperty(o => o.Total, m => m.Property(x => x.Currency).HasMaxLength(3));
            b.Ignore(o => o.DomainEvents);
            b.HasIndex(o => new { o.CustomerId, o.PlacedAt });

            // Private collections, reached through their backing fields.
            b.HasMany(o => o.Lines).WithOne().HasForeignKey("OrderId").OnDelete(DeleteBehavior.Cascade);
            b.Navigation(o => o.Lines).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
            b.HasMany(o => o.Notes).WithOne().HasForeignKey("OrderId").OnDelete(DeleteBehavior.Cascade);
            b.Navigation(o => o.Notes).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
        });

        mb.Entity<OrderLine>(b =>
        {
            b.ToTable("OrderLines");
            b.Property(l => l.Sku).HasMaxLength(50);
            b.ComplexProperty(l => l.Price, m => m.Property(x => x.Currency).HasMaxLength(3));
            b.Ignore(l => l.Subtotal);
        });

        mb.Entity<OrderNote>(b =>
        {
            b.ToTable("OrderNotes");
            b.Property(n => n.Text).HasMaxLength(Order.MaxNoteLength);
            b.Property(n => n.Author).HasMaxLength(100);
        });

        mb.Entity<OutboxMessage>(b =>
        {
            b.ToTable("OutboxMessages");
            b.Property(m => m.Type).HasMaxLength(200);
            b.HasIndex(m => new { m.ProcessedAt, m.OccurredAt });
        });
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // Timestamps as Unix milliseconds on every provider. It keeps the hand-written Dapper SQL
        // in OrderHistoryQuery identical on SQLite and PostgreSQL.
        builder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToUnixMs>();

        // SQLite has no decimal type (see Lesson 15). PostgreSQL keeps a real numeric column.
        if (Database.IsSqlite()) builder.Properties<decimal>().HaveConversion<double>();
        else builder.Properties<decimal>().HavePrecision(18, 2);
    }
}

public sealed class DateTimeOffsetToUnixMs() : ValueConverter<DateTimeOffset, long>(
    v => v.ToUnixTimeMilliseconds(), v => DateTimeOffset.FromUnixTimeMilliseconds(v));
