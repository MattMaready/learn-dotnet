using L13.TodoApi.Todos;
using Microsoft.AspNetCore.Http.HttpResults;

namespace L13.TodoApi.Tests;

// Exercise 3: handlers are just static methods. Call them directly with a fake store.
public class TodoEndpointUnitTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetById_Existing_ReturnsOk()
    {
        var store = Substitute.For<ITodoStore>();
        store.FindAsync(1, Arg.Any<CancellationToken>()).Returns(new TodoResponse(1, "Milk", false, null));

        var result = await TodoEndpoints.GetById(1, store, Ct);

        var ok = result.Result.ShouldBeOfType<Ok<TodoResponse>>();
        ok.Value!.Title.ShouldBe("Milk");
    }

    [Fact]
    public async Task GetById_Missing_ReturnsNotFound()
    {
        var store = Substitute.For<ITodoStore>();
        store.FindAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns((TodoResponse?)null);

        var result = await TodoEndpoints.GetById(42, store, Ct);

        result.Result.ShouldBeOfType<NotFound>();
    }

    [Fact]
    public async Task Create_ReturnsCreatedAtRoute()
    {
        var store = new InMemoryTodoStore();

        var result = await TodoEndpoints.Create(new CreateTodoRequest("  Walk dog ", null), store, Ct);

        result.RouteName.ShouldBe("GetTodo");
        result.Value!.Title.ShouldBe("Walk dog");
    }
}

public class InMemoryTodoStoreTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<InMemoryTodoStore> Seeded()
    {
        var store = new InMemoryTodoStore();
        await store.AddAsync(new("Buy milk", new DateOnly(2026, 3, 1)), Ct);
        await store.AddAsync(new("Call mom", null), Ct);
        await store.AddAsync(new("Book flights", new DateOnly(2026, 1, 1)), Ct);
        await store.UpdateAsync(2, new("Call mom", true, null), Ct);
        return store;
    }

    [Fact]
    public async Task List_FiltersBySearchAndDone()
    {
        var store = await Seeded();

        (await store.ListAsync(new TodoQuery(Search: "BOOK"), Ct)).Items.Single().Title.ShouldBe("Book flights");
        (await store.ListAsync(new TodoQuery(Done: true), Ct)).Items.Single().Id.ShouldBe(2);
    }

    [Fact]
    public async Task List_SortsAndPages()
    {
        var store = await Seeded();

        var page = await store.ListAsync(new TodoQuery(Page: 2, PageSize: 2, Sort: TodoSort.Title), Ct);

        page.TotalCount.ShouldBe(3);
        page.Items.Select(t => t.Title).ShouldBe(["Call mom"]);
    }

    [Fact]
    public async Task List_SortsByDueDate_NullsLast()
    {
        var store = await Seeded();

        var all = await store.ListAsync(new TodoQuery(Sort: TodoSort.DueOn), Ct);

        all.Items.Select(t => t.Id).ShouldBe([3, 1, 2]);
    }
}
