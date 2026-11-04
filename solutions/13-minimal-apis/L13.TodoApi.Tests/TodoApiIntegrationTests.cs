using System.Net;
using System.Net.Http.Json;
using L13.TodoApi.Middleware;
using L13.TodoApi.Todos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;

namespace L13.TodoApi.Tests;

// A preview of Lesson 23: boot the real app in memory and call it over HTTP.
public class TodoApiIntegrationTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Create_ThenGet_RoundTrips()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/todos", new CreateTodoRequest("Integration", null), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<TodoResponse>(Ct);
        var fetched = await client.GetFromJsonAsync<TodoResponse>(response.Headers.Location, Ct);
        fetched.ShouldBe(created);
    }

    [Fact]
    public async Task Create_EmptyTitle_Returns400ValidationProblem()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/todos", new { title = "" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Ct);
        problem!.Errors.Keys.ShouldContain(k => k.Contains("Title", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Get_Missing_Returns404()
    {
        var response = await factory.CreateClient().GetAsync("/todos/99999", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task CorrelationId_IsEchoed()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(CorrelationIdMiddleware.Header, "abc-123");

        var response = await client.GetAsync("/todos", Ct);

        response.Headers.GetValues(CorrelationIdMiddleware.Header).Single().ShouldBe("abc-123");
    }

    [Fact]
    public async Task Reports_WithoutTenant_Returns400()
    {
        var response = await factory.CreateClient().GetAsync("/reports/summary", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Reports_WithTenant_Returns200()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Tenant-Id", "contoso");

        var response = await client.GetAsync("/reports/summary", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task UnhandledException_Returns500ProblemDetails()
    {
        var response = await factory.CreateClient().GetAsync("/boom", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }
}
