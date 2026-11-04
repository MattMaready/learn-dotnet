using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using L17.SecureApi.Auth;
using Microsoft.AspNetCore.Http.HttpResults;

namespace L17.SecureApi;

public sealed record Todo(int Id, string OwnerId, string Title, bool IsDone);
public sealed record CreateTodo([Required, StringLength(200, MinimumLength = 1)] string Title);

public sealed class TodoStore
{
    private readonly ConcurrentDictionary<int, Todo> _todos = new();
    private int _nextId;

    public Todo Add(string ownerId, string title)
    {
        var todo = new Todo(Interlocked.Increment(ref _nextId), ownerId, title, false);
        _todos[todo.Id] = todo;
        return todo;
    }

    public IEnumerable<Todo> All => _todos.Values.OrderBy(t => t.Id);
    public Todo? Find(int id) => _todos.GetValueOrDefault(id);
    public bool Remove(int id) => _todos.TryRemove(id, out _);
}

// Exercise 1: every query is filtered by the current user. Asking for someone else's todo
// returns 404, not 403, so attackers can't even learn that it exists (no IDOR).
public static class TodoEndpoints
{
    public static void MapTodoEndpoints(this IEndpointRouteBuilder app)
    {
        var todos = app.MapGroup("/todos");   // authenticated by the fallback policy in Program.cs

        todos.MapGet("/", (TodoStore store, ICurrentUser user) =>
            TypedResults.Ok(store.All.Where(t => t.OwnerId == user.Id).ToList()));

        todos.MapGet("/{id:int}", Results<Ok<Todo>, NotFound> (int id, TodoStore store, ICurrentUser user) =>
            store.Find(id) is { } t && t.OwnerId == user.Id ? TypedResults.Ok(t) : TypedResults.NotFound());

        todos.MapPost("/", (CreateTodo body, TodoStore store, ICurrentUser user) =>
        {
            var todo = store.Add(user.Id!, body.Title);
            return TypedResults.Created($"/todos/{todo.Id}", todo);
        });

        // Exercise 2: ownership check + the working-hours policy.
        todos.MapDelete("/{id:int}", Results<NoContent, NotFound> (int id, TodoStore store, ICurrentUser user) =>
        {
            if (store.Find(id) is not { } t || t.OwnerId != user.Id) return TypedResults.NotFound();
            store.Remove(id);
            return TypedResults.NoContent();
        })
        .RequireAuthorization(Policies.WorkingHoursOnly);

        // Exercise 2: admins see everyone's todos.
        app.MapGet("/admin/todos", (TodoStore store) => TypedResults.Ok(store.All.ToList()))
            .RequireAuthorization(Policies.Admin);
    }
}
