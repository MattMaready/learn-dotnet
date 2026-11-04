# Lesson 23: Integration and End-to-End Testing

**Goal:** Test your application the way it really runs, with real HTTP, a real database, and real brokers, quickly and reliably. Use `WebApplicationFactory`, Testcontainers, Respawn, and Playwright, and design a test strategy for an enterprise codebase.

**Prerequisites:** Lesson 22 (and Docker Desktop running)
**Time:** about 4 hours

---

## 1. Why integration tests matter so much in .NET services

Most bugs in business applications live at the seams: SQL translation, migrations, serialization, middleware order, authorization, DI registrations, configuration. Unit tests with mocks can't catch these. Integration tests that boot your real app against a real database catch them all, and with modern tooling they're fast enough to run on every commit.

---

## 2. `WebApplicationFactory<TProgram>`

`Microsoft.AspNetCore.Mvc.Testing` boots your entire ASP.NET Core app **in memory** (no network ports) and gives you an `HttpClient` that talks to it.

```powershell
dotnet new xunit3 -o tests/Contoso.Orders.Api.IntegrationTests
dotnet add tests/Contoso.Orders.Api.IntegrationTests package Microsoft.AspNetCore.Mvc.Testing
dotnet add tests/Contoso.Orders.Api.IntegrationTests package Testcontainers.MsSql   # or Testcontainers.PostgreSql
dotnet add tests/Contoso.Orders.Api.IntegrationTests package Respawn
dotnet add tests/Contoso.Orders.Api.IntegrationTests reference src/Contoso.Orders.Api
```

Make sure the API's `Program.cs` ends with `public partial class Program;` (Lesson 13).

### A factory with a real database in a container

```csharp
public sealed class OrdersApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _db = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")   // recent Testcontainers versions take the image in the constructor
        .Build();

    private Respawner _respawner = null!;

    public async ValueTask InitializeAsync()
    {
        await _db.StartAsync();

        // Apply migrations once
        using var scope = Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
        await context.Database.MigrateAsync();

        _respawner = await Respawner.CreateAsync(_db.GetConnectionString(), new RespawnerOptions
        {
            TablesToIgnore = ["__EFMigrationsHistory"]
        });
    }

    public Task ResetDatabaseAsync() => _respawner.ResetAsync(_db.GetConnectionString());

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Orders", _db.GetConnectionString());

        builder.ConfigureTestServices(services =>
        {
            // Replace external dependencies you don't own
            services.RemoveAll<IPaymentGateway>();
            services.AddSingleton<IPaymentGateway, FakePaymentGateway>();

            // Replace authentication with a test scheme
            services.AddAuthentication(TestAuthHandler.SchemeName)
                    .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
        });
    }

    public override async ValueTask DisposeAsync()
    {
        await _db.DisposeAsync();
        await base.DisposeAsync();
    }
}
```

### Fake authentication for tests

```csharp
public sealed class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";
    public const string UserHeader = "X-Test-User";
    public const string RolesHeader = "X-Test-Roles";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(UserHeader, out var user))
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new List<Claim> { new("sub", user!), new("name", user!) };
        claims.AddRange(Request.Headers[RolesHeader].ToString()
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(r => new Claim(ClaimTypes.Role, r)));

        var identity = new ClaimsIdentity(claims, SchemeName);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}
```

(Make sure the app's default authentication scheme can be overridden in tests, e.g., by using `services.Configure<AuthenticationOptions>(o => o.DefaultScheme = TestAuthHandler.SchemeName)` as well.)

### Writing tests

Share one factory (and one container) across many test classes with a collection fixture:

```csharp
[CollectionDefinition(nameof(ApiCollection))]
public sealed class ApiCollection : ICollectionFixture<OrdersApiFactory>;

[Collection(nameof(ApiCollection))]
public sealed class PlaceOrderTests(OrdersApiFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();   // clean slate per test
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private HttpClient As(string user, params string[] roles)
    {
        _client.DefaultRequestHeaders.Remove(TestAuthHandler.UserHeader);
        _client.DefaultRequestHeaders.Remove(TestAuthHandler.RolesHeader);
        _client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, user);
        _client.DefaultRequestHeaders.Add(TestAuthHandler.RolesHeader, string.Join(',', roles));
        return _client;
    }

    [Fact]
    public async Task PlaceOrder_ValidRequest_Returns201AndPersists()
    {
        var ct = TestContext.Current.CancellationToken;
        var request = new PlaceOrderRequest([new("SKU-1", 2, 10m)]);

        var response = await As("alice").PostAsJsonAsync("/orders", request, ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<OrderResponse>(ct);
        created!.Total.ShouldBe(20m);

        var fetched = await _client.GetFromJsonAsync<OrderResponse>(response.Headers.Location, ct);
        fetched!.Id.ShouldBe(created.Id);
    }

    [Fact]
    public async Task PlaceOrder_EmptyLines_Returns400ProblemDetails()
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await As("alice").PostAsJsonAsync("/orders", new PlaceOrderRequest([]), ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(ct);
        problem!.Errors.ShouldContainKey("Lines");
    }

    [Fact]
    public async Task GetOrder_OtherUsersOrder_Returns404()
    {
        var ct = TestContext.Current.CancellationToken;
        var created = await (await As("alice").PostAsJsonAsync("/orders",
            new PlaceOrderRequest([new("SKU-1", 1, 5m)]), ct)).Content.ReadFromJsonAsync<OrderResponse>(ct);

        var response = await As("mallory").GetAsync($"/orders/{created!.Id}", ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);   // IDOR check (Lesson 17)
    }

    [Fact]
    public async Task GetOrders_Anonymous_Returns401()
    {
        var anonymous = factory.CreateClient();
        var response = await anonymous.GetAsync("/orders", TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
```

These tests exercise routing, auth, validation, DI, EF Core mappings, migrations, SQL, serialization, and ProblemDetails, all at once.

---

## 3. Testcontainers for everything

Testcontainers has modules for PostgreSQL, SQL Server, MySQL, Redis, RabbitMQ, Kafka, Azure Service Bus emulator, Azurite (Azure Storage), LocalStack (AWS), Keycloak, and more. The containers start in seconds and are cleaned up automatically.

Tips:
- **Share containers** per test run (collection fixtures) rather than per test.
- **Reset state between tests** with Respawn (deletes data in FK-safe order) or by wrapping each test in a transaction you roll back.
- In CI (GitHub Actions/Azure DevOps Linux agents), Docker is available, so the same tests run unchanged.

---

## 4. Testing messaging and background work

- **In-memory test harness**: MassTransit provides `ITestHarness` to assert messages were published/consumed without a real broker. Fast and good for handler logic.
- **Real broker** via Testcontainers for end-to-end confidence of serialization, routing, and the outbox.
- **Polling assertions** for eventually consistent results:

```csharp
static async Task Eventually(Func<Task<bool>> condition, TimeSpan timeout)
{
    var deadline = DateTime.UtcNow + timeout;
    while (DateTime.UtcNow < deadline)
    {
        if (await condition()) return;
        await Task.Delay(100);
    }
    throw new TimeoutException("Condition not met in time");
}
```

---

## 5. Contract tests

When services depend on each other's APIs or messages, **contract tests** catch breaking changes before deployment:

- **OpenAPI snapshot tests**: generate the OpenAPI document in a test and compare it with an approved file using **Verify** (snapshot testing). Any API change shows up as a diff in code review.
- **Consumer-driven contracts** with **PactNet**: consumers publish expectations; providers verify them in CI.

```csharp
[Fact]
public async Task OpenApi_Document_HasNotChanged()
{
    var json = await factory.CreateClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
    await VerifyJson(json);   // Verify.XunitV3
}
```

> **Licensing note:** recent versions of Verify fail the build until you add a sponsorship or license property to your project (its error message lists the options). That's a decision for you or your organization. The Lesson 23 solution shows a ~20-line hand-written snapshot check that does the same job without the library.

---

## 6. End-to-end UI tests with Playwright

For critical user journeys (sign in, place an order, pay), **Playwright for .NET** drives a real browser:

```csharp
[Fact]
public async Task Customer_CanPlaceOrder()
{
    using var playwright = await Playwright.CreateAsync();
    await using var browser = await playwright.Chromium.LaunchAsync();
    var page = await browser.NewPageAsync();

    await page.GotoAsync($"{BaseUrl}/products");
    await page.GetByRole(AriaRole.Button, new() { Name = "Add to cart" }).First.ClickAsync();
    await page.GetByRole(AriaRole.Link, new() { Name = "Cart" }).ClickAsync();
    await page.GetByRole(AriaRole.Button, new() { Name = "Place order" }).ClickAsync();

    await Expect(page.GetByText("Thank you for your order")).ToBeVisibleAsync();
}
```

E2E tests are slow and more brittle. Keep them few and focused on the highest-value journeys.

---

## 7. Load and performance tests

- **k6**, **NBomber** (C#), JMeter, or Azure Load Testing to measure throughput and latency under load.
- Run a baseline before releases and compare (Lesson 24).

---

## 8. A test strategy for an enterprise .NET service

| Layer | Tests | Tools | Run |
|---|---|---|---|
| Domain | Many unit tests of aggregates and value objects | xUnit, Shouldly | Every build (seconds) |
| Application handlers | Unit tests with fakes for external ports, or integration tests via the API | xUnit, NSubstitute | Every build |
| API + DB | Integration tests per endpoint: happy path, validation, auth, not found, concurrency | WebApplicationFactory, Testcontainers, Respawn | Every PR (a minute or two) |
| Architecture | Dependency rules | NetArchTest / ArchUnitNET | Every build |
| Contracts | OpenAPI snapshot, message contracts, Pact | Verify, PactNet | Every PR |
| E2E | Critical journeys | Playwright | Before deploy / nightly |
| Load | Throughput/latency baselines | k6, NBomber | Before major releases |

> **Coming from Java/Spring:** `WebApplicationFactory` ≈ `@SpringBootTest` with `MockMvc`/`WebTestClient`; Testcontainers is the same project family; Respawn ≈ `@Sql` cleanup scripts / Flyway clean.
>
> **Coming from Node:** `WebApplicationFactory` ≈ supertest against an in-process app; Playwright is the same tool.

---

## Exercises

> **Worked solutions:** [solutions/23-integration-testing](solutions/23-integration-testing/README.md). Try each exercise yourself before you look.

1. **Integration suite:** Build `OrdersApiFactory` with a SQL Server or PostgreSQL Testcontainer and Respawn. Write integration tests for every endpoint of your Order API covering: success, validation failure, not found, forbidden/IDOR, and concurrency conflict (412/409).
2. **Swap a dependency:** Replace the payment gateway with a fake that can be configured per test to decline payments. Test that a declined payment returns the right ProblemDetails and leaves no order in the database.
3. **DI smoke test:** Write a test that resolves every registered endpoint handler and service from `factory.Services` to catch registration mistakes.
4. **Messaging test:** Using a RabbitMQ Testcontainer, test that placing an order eventually produces a stock reservation in the inventory service's database.
5. **Snapshot the API:** Add a Verify-based OpenAPI snapshot test. Make a breaking change (rename a property) and see the test fail with a readable diff.
6. **CI timing:** Measure the total run time of your integration suite. If it's over 2 minutes, find out why (container startup? per-test resets?) and optimize.

## Check yourself

1. What does `WebApplicationFactory` do, and why does the API need `public partial class Program`?
2. Why use a real database in a container instead of EF's in-memory provider?
3. How do you isolate tests from each other when they share one database?
4. How do you test endpoints that require authentication without a real identity provider?
5. What's the purpose of OpenAPI snapshot tests and consumer-driven contract tests?

## Further reading

- Integration tests in ASP.NET Core: https://learn.microsoft.com/aspnet/core/test/integration-tests
- Testcontainers for .NET: https://dotnet.testcontainers.org/
- Respawn: https://github.com/jbogard/Respawn
- Verify: https://github.com/VerifyTests/Verify
- Playwright for .NET: https://playwright.dev/dotnet/
