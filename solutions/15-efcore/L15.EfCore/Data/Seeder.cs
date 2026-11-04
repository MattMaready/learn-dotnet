using Bogus;
using L15.EfCore.Model;
using Microsoft.EntityFrameworkCore;

namespace L15.EfCore.Data;

// Exercise 2: realistic fake data with Bogus. A fixed seed gives the same data every run.
public static class Seeder
{
    public static async Task SeedAsync(OrdersDbContext db, int customers = 1_000, int orders = 20_000,
        DateTimeOffset? now = null, CancellationToken ct = default)
    {
        if (await db.Customers.AnyAsync(ct)) return;

        Randomizer.Seed = new Random(1234);
        var today = now ?? DateTimeOffset.UtcNow;

        var customerFaker = new Faker<Customer>()
            .CustomInstantiator(f => new Customer
            {
                FullName = f.Name.FullName(),
                Email = f.Internet.Email(uniqueSuffix: f.UniqueIndex.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            });
        var customerList = customerFaker.Generate(customers);

        // ~5% of customers get no orders, for the "customers with no orders" query.
        var buyers = customerList.Take((int)(customers * 0.95)).ToList();
        var faker = new Faker();

        var orderList = new List<Order>(orders);
        for (int i = 0; i < orders; i++)
        {
            var order = new Order
            {
                Customer = faker.PickRandom(buyers),
                PlacedAt = today.AddDays(-faker.Random.Int(0, 365)).AddMinutes(-faker.Random.Int(0, 1440)),
                Status = faker.PickRandom<OrderStatus>(),
            };
            int lineCount = faker.Random.Int(1, 8);
            for (int l = 0; l < lineCount; l++)
            {
                order.Lines.Add(new OrderLine
                {
                    Sku = $"SKU-{faker.Random.Int(1, 500):0000}",
                    Quantity = faker.Random.Int(1, 5),
                    UnitPrice = Math.Round(faker.Random.Decimal(1, 250), 2),
                });
            }
            orderList.Add(order);
        }

        db.Customers.AddRange(customerList);
        db.Orders.AddRange(orderList);
        await db.SaveChangesAsync(ct);   // EF batches these inserts
        db.ChangeTracker.Clear();
    }
}
