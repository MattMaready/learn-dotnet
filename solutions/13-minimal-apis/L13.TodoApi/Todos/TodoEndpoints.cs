using Microsoft.AspNetCore.Http.HttpResults;

namespace L13.TodoApi.Todos;

public static class TodoEndpoints
{
    public static IEndpointRouteBuilder MapTodoEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/todos").WithTags("Todos");

        group.MapGet("/", GetAll).WithName("GetTodos");
        group.MapGet("/{id:int}", GetById).WithName("GetTodo");
        group.MapPost("/", Create);
        group.MapPut("/{id:int}", Update);
        group.MapDelete("/{id:int}", Delete);

        return routes;
    }

    // Handlers are plain static methods, so unit tests can call them directly (exercise 3).
    internal static async Task<Ok<PagedResult<TodoResponse>>> GetAll(
        [AsParameters] TodoQuery query, ITodoStore store, CancellationToken ct) =>
        TypedResults.Ok(await store.ListAsync(query, ct));

    internal static async Task<Results<Ok<TodoResponse>, NotFound>> GetById(
        int id, ITodoStore store, CancellationToken ct) =>
        await store.FindAsync(id, ct) is { } todo
            ? TypedResults.Ok(todo)
            : TypedResults.NotFound();

    internal static async Task<CreatedAtRoute<TodoResponse>> Create(
        CreateTodoRequest request, ITodoStore store, CancellationToken ct)
    {
        // Validation (AddValidation in Program.cs) has already rejected invalid requests with a 400.
        var created = await store.AddAsync(request, ct);
        return TypedResults.CreatedAtRoute(created, "GetTodo", new { id = created.Id });
    }

    internal static async Task<Results<NoContent, NotFound>> Update(
        int id, UpdateTodoRequest request, ITodoStore store, CancellationToken ct) =>
        await store.UpdateAsync(id, request, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    internal static async Task<Results<NoContent, NotFound>> Delete(
        int id, ITodoStore store, CancellationToken ct) =>
        await store.DeleteAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
}
