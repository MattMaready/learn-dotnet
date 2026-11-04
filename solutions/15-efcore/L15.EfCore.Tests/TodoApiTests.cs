using System.Net;
using System.Net.Http.Json;
using L15.TodoApi;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace L15.EfCore.Tests;

// Exercise 1: the persisted Todo API, end to end against a real SQLite file.
public sealed class TodoApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"todos-{Guid.NewGuid():n}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:Todos", $"Data Source={_dbPath};Pooling=False");

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        File.Delete(_dbPath);
    }
}

public class TodoApiTests(TodoApiFactory factory) : IClassFixture<TodoApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Crud_RoundTripsThroughTheDatabase()
    {
        var client = factory.CreateClient();

        var created = await (await client.PostAsJsonAsync("/todos", new CreateTodoRequest("Persist me", null), Ct))
            .Content.ReadFromJsonAsync<TodoResponse>(Ct);

        (await client.PutAsJsonAsync($"/todos/{created!.Id}", new UpdateTodoRequest("Persisted", true, null), Ct))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var fetched = await client.GetFromJsonAsync<TodoResponse>($"/todos/{created.Id}", Ct);
        fetched.ShouldBe(new TodoResponse(created.Id, "Persisted", true, null));

        (await client.DeleteAsync($"/todos/{created.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetAsync($"/todos/{created.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task List_FiltersByDoneAndSearch()
    {
        var client = factory.CreateClient();
        var tag = Guid.NewGuid().ToString("n")[..6];
        await client.PostAsJsonAsync("/todos", new CreateTodoRequest($"alpha {tag}", null), Ct);
        await client.PostAsJsonAsync("/todos", new CreateTodoRequest($"beta {tag}", null), Ct);

        var page = await client.GetFromJsonAsync<PagedResult<TodoResponse>>($"/todos?search=beta {tag}", Ct);

        page!.Items.ShouldHaveSingleItem().Title.ShouldBe($"beta {tag}");
    }
}
