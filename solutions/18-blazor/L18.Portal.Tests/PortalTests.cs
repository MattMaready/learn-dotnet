using System.Net;
using System.Security.Claims;
using L18.Portal.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace L18.Portal.Tests;

public sealed class OrderServiceTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private OrderService _service = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Factory(DbContextOptions<PortalDbContext> options) : IDbContextFactory<PortalDbContext>
    {
        public PortalDbContext CreateDbContext() => new(options);
    }

    public async ValueTask InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PortalDbContext>().UseSqlite(_connection).Options;
        await using (var db = new PortalDbContext(options)) await PortalSeeder.SeedAsync(db);
        _service = new OrderService(new Factory(options));
    }

    public async ValueTask DisposeAsync() => await _connection.DisposeAsync();

    private static ClaimsPrincipal User(params string[] roles) =>
        new(new ClaimsIdentity(roles.Select(r => new Claim(ClaimTypes.Role, r)), "test"));

    [Fact]
    public async Task Page_SortsByTotalInTheDatabase()
    {
        var (items, total) = await _service.PageAsync(q => q.OrderByDescending(o => o.Total), 0, 10, null, Ct);

        total.ShouldBe(500);
        items.Select(i => i.Total).ShouldBeInOrder(SortDirection.Descending);
    }

    [Fact]
    public async Task Page_FiltersByCustomer()
    {
        var (items, _) = await _service.PageAsync(q => q.OrderBy(o => o.Id), 0, 50, "Hopper", Ct);
        items.ShouldAllBe(i => i.CustomerName == "Grace Hopper");
    }

    [Fact]
    public async Task Cancel_ByViewer_IsRejectedByTheService()
    {
        var (items, _) = await _service.PageAsync(q => q.Where(o => o.Status == OrderStatus.Pending), 0, 1, null, Ct);

        await Should.ThrowAsync<NotAllowedException>(() => _service.CancelAsync(items[0].Id, User(), Ct));
    }

    [Fact]
    public async Task Cancel_ByAdmin_Works_OnlyForPending()
    {
        var (pending, _) = await _service.PageAsync(q => q.Where(o => o.Status == OrderStatus.Pending), 0, 1, null, Ct);
        var (shipped, _) = await _service.PageAsync(q => q.Where(o => o.Status == OrderStatus.Shipped), 0, 1, null, Ct);
        var admin = User(OrderService.AdminRole);

        await _service.CancelAsync(pending[0].Id, admin, Ct);
        await Should.ThrowAsync<InvalidOperationException>(() => _service.CancelAsync(shipped[0].Id, admin, Ct));
    }

    [Fact]
    public async Task Create_SavesLines()
    {
        var id = await _service.CreateAsync("Test Customer", [new("A", 2, 10m), new("B", 1, 5m)], Ct);

        var (items, _) = await _service.PageAsync(q => q.Where(o => o.Id == id), 0, 1, null, Ct);
        items.Single().Total.ShouldBe(25m);
    }
}

// Smoke test: the pages render (prerendered on the server) without errors.
public sealed class PortalFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"portal-{Guid.NewGuid():n}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:Portal", $"Data Source={_dbPath};Pooling=False");

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        File.Delete(_dbPath);
    }
}

public class PageSmokeTests(PortalFactory factory) : IClassFixture<PortalFactory>
{
    [Theory]
    [InlineData("/", "Contoso Portal")]
    [InlineData("/orders", "Orders")]
    [InlineData("/orders/new", "New order")]
    public async Task Page_Renders(string url, string expectedText)
    {
        var response = await factory.CreateClient().GetAsync(url, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain(expectedText);
    }
}
