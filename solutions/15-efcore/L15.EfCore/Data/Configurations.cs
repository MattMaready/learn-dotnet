using L15.EfCore.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace L15.EfCore.Data;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> b)
    {
        b.Property(c => c.FullName).HasMaxLength(200).IsRequired();
        b.Property(c => c.Email).HasMaxLength(320).IsRequired();
        b.HasIndex(c => c.Email).IsUnique();
    }
}

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> b)
    {
        b.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);   // readable in the database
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
        b.HasIndex(o => o.Status);
    }
}

internal sealed class OrderLineConfiguration : IEntityTypeConfiguration<OrderLine>
{
    public void Configure(EntityTypeBuilder<OrderLine> b)
    {
        b.Property(l => l.Sku).HasMaxLength(50);
    }
}
