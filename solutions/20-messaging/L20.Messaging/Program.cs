using L20.Messaging;
using L20.Messaging.Carts;
using L20.Messaging.Email;
using L20.Messaging.Inventory;
using L20.Messaging.Messaging;
using L20.Messaging.Ordering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// A walkthrough of the whole lesson in one process.
var builder = Host.CreateApplicationBuilder(args);
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
builder.Services.AddMessagingDemo();
builder.Services.AddHostedService<ExpiredCartCleaner>();
builder.Services.AddHostedService<EmailWorker>();
builder.Services.AddHostedService<OutboxRelayService>();

using var host = builder.Build();
await MessagingSetup.InitializeAsync(host.Services);
await host.StartAsync();

var sp = host.Services;
var bus = sp.GetRequiredService<InMemoryMessageBus>();

Console.WriteLine("== Exercise 2: queue an email from 'a request' ==");
await sp.GetRequiredService<EmailQueue>().EnqueueAsync(new EmailJob("ada@example.com", "Welcome!", "Thanks for joining."));

Console.WriteLine();
Console.WriteLine("== Exercises 3-5: place three orders through the outbox ==");
Console.WriteLine("The broker is DOWN for the first second, to show the outbox holding messages.");
bus.FailWhen = _ => true;

var orders = new List<Guid>();
await using (var scope = sp.CreateAsyncScope())
{
    var place = scope.ServiceProvider.GetRequiredService<PlaceOrderHandler>();
    orders.Add(await place.HandleAsync("TENT", 2, 398m, CancellationToken.None));    // confirmed
    orders.Add(await place.HandleAsync("STOVE", 5, 250m, CancellationToken.None));   // not enough stock
    orders.Add(await place.HandleAsync("TENT", 1, 5_000m, CancellationToken.None));  // payment declined -> stock released
}

await Task.Delay(1500);
Console.WriteLine("Broker back up.");
bus.FailWhen = null;
await Task.Delay(2500);   // let the relay publish and the saga finish

await using (var scope = sp.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
    foreach (var o in await db.Orders.OrderBy(o => o.Id).ToListAsync())
        Console.WriteLine($"  Order {o.Sku,-5} x{o.Quantity} {o.Total,8:C}: {o.Status} {o.RejectionReason}");

    var outbox = await db.Outbox.ToListAsync();
    Console.WriteLine($"  Outbox: {outbox.Count(m => m.ProcessedAt != null)}/{outbox.Count} published, " +
                      $"{outbox.Sum(m => m.Attempts)} failed attempts while the broker was down");

    var inventory = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
    foreach (var s in await inventory.Stock.ToListAsync())
        Console.WriteLine($"  Stock {s.Sku,-5}: available {s.Available}, reserved {s.Reserved}");
}

Console.WriteLine();
Console.WriteLine("== Exercise 4: redeliver the first OrderPlaced (at-least-once delivery) ==");
var firstOrderPlaced = bus.Published.First(e => e.Type == nameof(OrderPlaced));
await bus.PublishAsync(firstOrderPlaced, CancellationToken.None);
await using (var scope = sp.CreateAsyncScope())
{
    var tent = await scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Stock.FindAsync("TENT");
    Console.WriteLine($"  TENT still has {tent!.Reserved} reserved: the duplicate was skipped.");
}

await host.StopAsync();
