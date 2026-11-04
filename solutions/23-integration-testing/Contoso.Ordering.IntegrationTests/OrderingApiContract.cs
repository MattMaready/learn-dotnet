using System.Net;
using System.Net.Http.Json;
using Contoso.Ordering.Api.Features.Orders;
using Contoso.Ordering.Application;
using Contoso.Ordering.Infrastructure;
using Contoso.Ordering.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Contoso.Ordering.IntegrationTests;

// Exercise 1: one suite of integration tests, run against EVERY database provider by the
// subclasses at the bottom. Each test goes through real HTTP, auth, validation, EF Core and SQL.
public abstract class OrderingApiContract<TFactory>(TFactory factory) : IAsyncLifetime
    where TFactory : OrderingApiFactory
{
    protected TFactory Factory { get; } = factory;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        Assert.SkipWhen(Factory.UnavailableReason is not null, Factory.UnavailableReason ?? "");
        await Factory.ResetDatabaseAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static PlaceOrderRequest ValidOrder() =>
        new([new PlaceOrderLine("TENT-1", 2, 199m, "USD"), new PlaceOrderLine("STOVE-1", 1, 49.5m, "USD")]);

    private async Task<(HttpClient Client, OrderResponse Order)> PlaceOrderAsync(Guid? customer = null)
    {
        var client = Factory.ClientFor(customer ?? Guid.NewGuid());
        var response = await client.PostAsJsonAsync("/orders", ValidOrder(), Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (client, (await response.Content.ReadFromJsonAsync<OrderResponse>(Ct))!);
    }

    [Fact]
    public async Task PlaceOrder_Returns201_AndCanBeReadBack()
    {
        var client = Factory.ClientFor(Guid.NewGuid());

        var response = await client.PostAsJsonAsync("/orders", ValidOrder(), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<OrderResponse>(Ct);
        created!.Total.ShouldBe(447.5m);

        var fetched = await client.GetFromJsonAsync<OrderResponse>(response.Headers.Location, Ct);
        fetched!.Lines.Count.ShouldBe(2);
        fetched.Status.ShouldBe("Placed");
    }

    // Lesson 22 exercise 4: the domain event landed in the outbox in the same transaction.
    [Fact]
    public async Task PlaceOrder_WritesOrderPlacedToTheOutbox()
    {
        var (_, order) = await PlaceOrderAsync();

        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderingDbContext>();
        var messages = await db.OutboxMessages.Where(m => m.Type == "OrderPlaced").ToListAsync(Ct);
        messages.ShouldContain(m => m.Payload.Contains(order.Id.ToString()));
    }

    [Fact]
    public async Task PlaceOrder_InvalidRequest_Returns400ValidationProblem()
    {
        var response = await Factory.ClientFor(Guid.NewGuid()).PostAsJsonAsync("/orders", new { lines = Array.Empty<object>() }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Ct))!.Errors.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task PlaceOrder_DomainRuleViolation_Returns400WithCode()
    {
        var request = new PlaceOrderRequest([new("A", 1, 10m, "USD"), new("B", 1, 10m, "EUR")]);

        var response = await Factory.ClientFor(Guid.NewGuid()).PostAsJsonAsync("/orders", request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("order.validation.mixed_currencies");
    }

    [Fact]
    public async Task Anonymous_Returns401()
    {
        (await Factory.CreateClient().GetAsync("/orders", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task OtherCustomersOrder_Returns404_NotTheOrder()
    {
        var (_, order) = await PlaceOrderAsync();
        var mallory = Factory.ClientFor(Guid.NewGuid());

        (await mallory.GetAsync($"/orders/{order.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await mallory.PostAsJsonAsync($"/orders/{order.Id}/cancel", new CancelOrderRequest("hijack"), Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await mallory.PostAsJsonAsync($"/orders/{order.Id}/notes", new AddNoteRequest("hi"), Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Ship_RequiresWarehouseRole_ThenCancelReturns409()
    {
        var (customer, order) = await PlaceOrderAsync();

        (await customer.PostAsync($"/orders/{order.Id}/ship", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var warehouse = Factory.ClientFor(Guid.NewGuid(), "Warehouse");
        (await warehouse.PostAsync($"/orders/{order.Id}/ship", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var cancel = await customer.PostAsJsonAsync($"/orders/{order.Id}/cancel", new CancelOrderRequest("too late"), Ct);
        cancel.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Cancel_IsIdempotent()
    {
        var (customer, order) = await PlaceOrderAsync();

        (await customer.PostAsJsonAsync($"/orders/{order.Id}/cancel", new CancelOrderRequest("oops"), Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await customer.PostAsJsonAsync($"/orders/{order.Id}/cancel", new CancelOrderRequest("oops"), Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Notes_AreSavedOnTheOrder()
    {
        var (customer, order) = await PlaceOrderAsync();

        (await customer.PostAsJsonAsync($"/orders/{order.Id}/notes", new AddNoteRequest("Leave at the door"), Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var fetched = await customer.GetFromJsonAsync<OrderResponse>($"/orders/{order.Id}", Ct);
        fetched!.Notes.ShouldHaveSingleItem().Text.ShouldBe("Leave at the door");
    }

    [Fact]
    public async Task ListAndHistory_ShowOnlyMyOrders_OnEveryProvider()
    {
        var me = Guid.NewGuid();
        var (client, first) = await PlaceOrderAsync(me);
        var (_, second) = await PlaceOrderAsync(me);
        await PlaceOrderAsync();   // someone else's

        var list = await client.GetFromJsonAsync<List<ListCustomerOrders.Item>>("/orders", Ct);
        var history = await client.GetFromJsonAsync<List<OrderHistoryRow>>("/orders/history", Ct);   // hand-written Dapper SQL

        list!.Select(o => o.Id).ShouldBe([second.Id, first.Id], ignoreOrder: true);
        history!.Select(h => Guid.Parse(h.Id)).ShouldBe([second.Id, first.Id], ignoreOrder: true);
        history!.ShouldAllBe(h => h.LineCount == 2 && h.Currency == "USD" && Math.Abs(h.Total - 447.5) < 0.001);
    }
}

[CollectionDefinition(nameof(SqliteCollection))]
public sealed class SqliteCollection : ICollectionFixture<SqliteOrderingApiFactory>;

[CollectionDefinition(nameof(PostgresCollection))]
public sealed class PostgresCollection : ICollectionFixture<PostgresOrderingApiFactory>;

[Collection(nameof(SqliteCollection))]
public sealed class SqliteOrderingApiTests(SqliteOrderingApiFactory factory) : OrderingApiContract<SqliteOrderingApiFactory>(factory);

[Collection(nameof(PostgresCollection))]
public sealed class PostgresOrderingApiTests(PostgresOrderingApiFactory factory) : OrderingApiContract<PostgresOrderingApiFactory>(factory);
