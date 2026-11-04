using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using L17.SecureApi;
using L17.SecureApi.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace L17.SecureApi.Tests;

public sealed class SecureApiFactory : WebApplicationFactory<Program>
{
    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 3, 2, 10, 0, 0, TimeSpan.Zero));   // 10:00 UTC

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
        });

    // Real signed JWTs, using the same key the API validates with.
    public HttpClient As(string user, params string[] roles)
    {
        var token = DevTokens.Create(Services.GetRequiredService<DevTokenOptions>(), user, roles);
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}

public class SecureApiTests(SecureApiFactory factory) : IClassFixture<SecureApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task NoToken_Returns401_EvenWithoutExplicitRequireAuthorization()
    {
        (await factory.CreateClient().GetAsync("/todos", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Health_IsAnonymous() =>
        (await factory.CreateClient().GetAsync("/health", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

    [Fact]
    public async Task TamperedToken_Returns401()
    {
        var client = factory.As("alice");
        var token = client.DefaultRequestHeaders.Authorization!.Parameter!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token[..^4] + "AAAA");

        (await client.GetAsync("/todos", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task UsersOnlySeeTheirOwnTodos()
    {
        var alice = factory.As("alice-1");
        var bob = factory.As("bob-1");
        var created = await (await alice.PostAsJsonAsync("/todos", new CreateTodo("Alice only"), Ct)).Content.ReadFromJsonAsync<Todo>(Ct);

        (await bob.GetAsync($"/todos/{created!.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);   // no IDOR
        (await bob.GetFromJsonAsync<List<Todo>>("/todos", Ct))!.ShouldBeEmpty();
        (await bob.DeleteAsync($"/todos/{created.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await alice.GetFromJsonAsync<List<Todo>>("/todos", Ct))!.ShouldHaveSingleItem().OwnerId.ShouldBe("alice-1");
    }

    [Fact]
    public async Task AdminEndpoint_RequiresAdminRole()
    {
        (await factory.As("alice-2").GetAsync("/admin/todos", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await factory.As("root", "Admin").GetAsync("/admin/todos", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Delete_OutsideWorkingHours_Returns403()
    {
        var alice = factory.As("alice-3");
        var created = await (await alice.PostAsJsonAsync("/todos", new CreateTodo("Late night"), Ct)).Content.ReadFromJsonAsync<Todo>(Ct);

        // FakeTimeProvider only moves forward, and this factory's clock is shared by every test in
        // the class. So go to 22:00, then on to 10:00 the next morning (working hours again).
        factory.Time.Advance(TimeSpan.FromHours(12));
        (await alice.DeleteAsync($"/todos/{created!.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        factory.Time.Advance(TimeSpan.FromHours(12));
        (await alice.DeleteAsync($"/todos/{created.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }
}
