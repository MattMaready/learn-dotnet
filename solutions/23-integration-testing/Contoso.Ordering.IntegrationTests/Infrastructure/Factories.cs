using System.Net.Http.Headers;
using Contoso.Ordering.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Respawn;
using Testcontainers.PostgreSql;

namespace Contoso.Ordering.IntegrationTests.Infrastructure;

// The real app, booted in memory, with authentication swapped for TestAuthHandler.
public abstract class OrderingApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Set when the database can't be started (e.g. Docker isn't running); tests then skip.
    public string? UnavailableReason { get; protected set; }

    protected abstract void ConfigureDatabase(IWebHostBuilder builder);
    public abstract ValueTask InitializeAsync();
    public virtual Task ResetDatabaseAsync() => Task.CompletedTask;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        ConfigureDatabase(builder);

        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(TestAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
            services.Configure<AuthenticationOptions>(o =>
            {
                o.DefaultScheme = TestAuthHandler.SchemeName;
                o.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                o.DefaultChallengeScheme = TestAuthHandler.SchemeName;
            });
        });
    }

    public HttpClient ClientFor(Guid customer, params string[] roles)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, customer.ToString());
        if (roles.Length > 0) client.DefaultRequestHeaders.Add(TestAuthHandler.RolesHeader, string.Join(',', roles));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    protected async Task CreateSchemaAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OrderingDbContext>().Database.EnsureCreatedAsync();
    }
}

// Always runs: a SQLite file per test run. SQLite has no Respawn support, so tests isolate
// themselves by using a fresh customer ID each time instead of wiping the database.
public sealed class SqliteOrderingApiFactory : OrderingApiFactory
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ordering-{Guid.NewGuid():n}.db");

    protected override void ConfigureDatabase(IWebHostBuilder builder)
    {
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("ConnectionStrings:Ordering", $"Data Source={_dbPath};Pooling=False");
    }

    public override async ValueTask InitializeAsync() => await CreateSchemaAsync();

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        File.Delete(_dbPath);
    }
}

// The production-like setup: real PostgreSQL in a throwaway container, reset with Respawn.
public sealed class PostgresOrderingApiFactory : OrderingApiFactory
{
    private PostgreSqlContainer? _container;
    private Respawner? _respawner;

    protected override void ConfigureDatabase(IWebHostBuilder builder)
    {
        builder.UseSetting("Database:Provider", "Postgres");
        builder.UseSetting("ConnectionStrings:Ordering", _container?.GetConnectionString() ?? "Host=unavailable");
        builder.UseSetting("Database:CreateOnStartup", "false");
    }

    public override async ValueTask InitializeAsync()
    {
        try
        {
            _container = new PostgreSqlBuilder("postgres:17-alpine").Build();
            await _container.StartAsync();
        }
        catch (Exception ex)
        {
            UnavailableReason = $"PostgreSQL container could not start (is Docker running?): {ex.GetType().Name}";
            return;
        }

        await CreateSchemaAsync();

        await using var connection = new NpgsqlConnection(_container.GetConnectionString());
        await connection.OpenAsync();
        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions { DbAdapter = DbAdapter.Postgres });
    }

    public override async Task ResetDatabaseAsync()
    {
        if (_respawner is null || _container is null) return;
        await using var connection = new NpgsqlConnection(_container.GetConnectionString());
        await connection.OpenAsync();
        await _respawner.ResetAsync(connection);
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (_container is not null) await _container.DisposeAsync();
    }
}
