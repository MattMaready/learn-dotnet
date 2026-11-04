using Microsoft.EntityFrameworkCore;

namespace L18.Portal.Data;

public enum OrderStatus { Pending, Shipped, Cancelled }

public sealed class Order
{
    public int Id { get; set; }
    public required string CustomerName { get; set; }
    public DateTime PlacedAt { get; set; }
    public OrderStatus Status { get; set; }
    public List<OrderLine> Lines { get; set; } = [];
}

public sealed class OrderLine
{
    public int Id { get; set; }
    public required string Sku { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public sealed class PortalDbContext(DbContextOptions<PortalDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        b.Properties<decimal>().HaveConversion<double>();   // SQLite: see Lesson 15
        b.Properties<string>().HaveMaxLength(200);
    }

    protected override void OnModelCreating(ModelBuilder b) =>
        b.Entity<Order>().Property(o => o.Status).HasConversion<string>();
}

public static class PortalSeeder
{
    public static async Task SeedAsync(PortalDbContext db)
    {
        await db.Database.EnsureCreatedAsync();
        if (await db.Orders.AnyAsync()) return;

        var random = new Random(18);
        string[] customers = ["Ada Lovelace", "Grace Hopper", "Alan Turing", "Margaret Hamilton", "Linus Torvalds", "Barbara Liskov"];
        for (int i = 0; i < 500; i++)
        {
            var order = new Order
            {
                CustomerName = customers[random.Next(customers.Length)],
                PlacedAt = DateTime.UtcNow.Date.AddDays(-random.Next(0, 120)),
                Status = random.Next(4) == 0 ? OrderStatus.Shipped : OrderStatus.Pending,
            };
            for (int l = 0; l < random.Next(1, 5); l++)
                order.Lines.Add(new OrderLine { Sku = $"SKU-{random.Next(1, 99):00}", Quantity = random.Next(1, 4), UnitPrice = random.Next(5, 300) });
            db.Orders.Add(order);
        }
        await db.SaveChangesAsync();
    }
}
