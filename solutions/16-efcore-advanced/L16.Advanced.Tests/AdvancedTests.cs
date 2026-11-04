using System.Net;
using System.Net.Http.Json;
using L16.Advanced;
using L16.Advanced.Data;
using L16.Advanced.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace L16.Advanced.Tests;

public sealed class AdvancedApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"advanced-{Guid.NewGuid():n}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:App", $"Data Source={_dbPath};Pooling=False");

    public HttpClient ClientFor(string tenant, string user = "tester")
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(HeaderTenantContext.Header, tenant);
        client.DefaultRequestHeaders.Add("X-User-Id", user);
        return client;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        File.Delete(_dbPath);
    }
}

public class ConcurrencyTests(AdvancedApiFactory factory) : IClassFixture<AdvancedApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task StaleETag_Returns412_CurrentETag_Succeeds()
    {
        var client = factory.CreateClient();
        var created = await (await client.PostAsJsonAsync("/products", new UpsertProduct("Tent", 199), Ct))
            .Content.ReadFromJsonAsync<ProductDto>(Ct);

        var read = await client.GetAsync($"/products/{created!.Id}", Ct);
        var etag = read.Headers.ETag!.Tag;

        // First writer wins
        using var first = new HttpRequestMessage(HttpMethod.Put, $"/products/{created.Id}") { Content = JsonContent.Create(new UpsertProduct("Tent v2", 189)) };
        first.Headers.IfMatch.ParseAdd(etag);
        (await client.SendAsync(first, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Second writer used the same (now stale) ETag
        using var second = new HttpRequestMessage(HttpMethod.Put, $"/products/{created.Id}") { Content = JsonContent.Create(new UpsertProduct("Lost update", 1)) };
        second.Headers.IfMatch.ParseAdd(etag);
        (await client.SendAsync(second, Ct)).StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);

        (await client.GetFromJsonAsync<ProductDto>($"/products/{created.Id}", Ct))!.Name.ShouldBe("Tent v2");
    }

    [Fact]
    public async Task MissingIfMatch_Returns428()
    {
        var client = factory.CreateClient();
        var created = await (await client.PostAsJsonAsync("/products", new UpsertProduct("Stove", 50), Ct))
            .Content.ReadFromJsonAsync<ProductDto>(Ct);

        var response = await client.PutAsJsonAsync($"/products/{created!.Id}", new UpsertProduct("x", 1), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.PreconditionRequired);
    }
}

public class InvoiceTests(AdvancedApiFactory factory) : IClassFixture<AdvancedApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Create_SetsAuditFields()
    {
        var client = factory.ClientFor("audit-tenant", user: "alice");

        var invoice = await (await client.PostAsJsonAsync("/invoices", new CreateInvoice("A-1", 10), Ct))
            .Content.ReadFromJsonAsync<InvoiceDto>(Ct);

        invoice!.CreatedBy.ShouldBe("alice");
    }

    [Fact]
    public async Task Delete_IsSoft_AndShowsInRecycleBin()
    {
        var client = factory.ClientFor("soft-tenant");
        var invoice = await (await client.PostAsJsonAsync("/invoices", new CreateInvoice("S-1", 10), Ct))
            .Content.ReadFromJsonAsync<InvoiceDto>(Ct);

        (await client.DeleteAsync($"/invoices/{invoice!.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await client.GetFromJsonAsync<List<InvoiceDto>>("/invoices", Ct))!.ShouldNotContain(i => i.Id == invoice.Id);
        (await client.GetFromJsonAsync<List<InvoiceDto>>("/invoices/deleted", Ct))!.ShouldContain(i => i.Id == invoice.Id && i.IsDeleted);

        // The row really is still in the database
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM Invoices WHERE Number = 'S-1'").SingleAsync(Ct)).ShouldBe(1);
    }

    [Fact]
    public async Task Tenants_CannotSeeEachOthersInvoices_EvenInRecycleBin()
    {
        var a = factory.ClientFor("tenant-a");
        var b = factory.ClientFor("tenant-b");
        var invoice = await (await a.PostAsJsonAsync("/invoices", new CreateInvoice("T-1", 10), Ct))
            .Content.ReadFromJsonAsync<InvoiceDto>(Ct);
        await a.DeleteAsync($"/invoices/{invoice!.Id}", Ct);

        (await b.GetFromJsonAsync<List<InvoiceDto>>("/invoices", Ct))!.ShouldBeEmpty();
        (await b.GetFromJsonAsync<List<InvoiceDto>>("/invoices/deleted", Ct))!.ShouldBeEmpty();
        (await b.DeleteAsync($"/invoices/{invoice.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}

public class ReportTests(AdvancedApiFactory factory) : IClassFixture<AdvancedApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EfAndDapperReports_Agree()
    {
        var client = factory.CreateClient();

        var ef = await client.GetFromJsonAsync<List<MonthlyRevenue>>("/reports/monthly-revenue", Ct);
        var dapper = await client.GetFromJsonAsync<List<MonthlyRevenue>>("/reports/monthly-revenue?dapper=true", Ct);

        ef.ShouldNotBeEmpty();
        dapper.ShouldBe(ef);
        ef!.Select(r => r.Currency).Distinct().ShouldBe(["EUR", "USD"], ignoreOrder: true);
    }

    [Fact]
    public async Task KeysetPaging_VisitsEveryOrderOnce_InTheSameOrderAsOffset()
    {
        var client = factory.CreateClient();
        var seen = new List<Guid>();
        string? cursor = null;
        do
        {
            var url = cursor is null ? "/orders?pageSize=200" : $"/orders?pageSize=200&after={Uri.EscapeDataString(cursor)}";
            var page = await client.GetFromJsonAsync<KeysetPage>(url, Ct);
            seen.AddRange(page!.Items.Select(i => i.Id));
            cursor = page.NextCursor;
        }
        while (cursor is not null);

        seen.Count.ShouldBe(2_000);
        seen.Distinct().Count().ShouldBe(2_000);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var offsetOrder = (await Reports.OrdersOffset(db, 0, 2_000, Ct)).Select(o => o.Id);
        seen.ShouldBe(offsetOrder);
    }
}

public class OrderDomainTests
{
    private static Order NewOrder() =>
        new(Guid.NewGuid(), new ShippingAddress("1 Main", "Seattle", "98101", "US"), DateTimeOffset.UtcNow);

    [Fact]
    public void Total_SumsLines()
    {
        var order = NewOrder();
        order.AddLine("A", 2, new Money(10, "USD"));
        order.AddLine("B", 1, new Money(5, "USD"));

        order.Total().ShouldBe(new Money(25, "USD"));
    }

    [Fact]
    public void MixedCurrencies_AreRejected()
    {
        var order = NewOrder();
        order.AddLine("A", 1, new Money(10, "USD"));

        Should.Throw<DomainException>(() => order.AddLine("B", 1, new Money(5, "EUR"))).Code.ShouldBe("order.currency");
    }

    [Fact]
    public void PlacedOrder_CannotChange()
    {
        var order = NewOrder();
        order.AddLine("A", 1, new Money(10, "USD"));
        order.Place();

        Should.Throw<DomainException>(() => order.AddLine("B", 1, new Money(5, "USD"))).Code.ShouldBe("order.locked");
    }

    [Fact]
    public void EmptyOrder_CannotBePlaced() =>
        Should.Throw<DomainException>(() => NewOrder().Place()).Code.ShouldBe("order.empty");
}
