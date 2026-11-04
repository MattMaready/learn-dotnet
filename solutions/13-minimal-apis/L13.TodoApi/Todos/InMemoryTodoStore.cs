using System.Collections.Concurrent;

namespace L13.TodoApi.Todos;

public interface ITodoStore
{
    Task<PagedResult<TodoResponse>> ListAsync(TodoQuery query, CancellationToken ct);
    Task<TodoResponse?> FindAsync(int id, CancellationToken ct);
    Task<TodoResponse> AddAsync(CreateTodoRequest request, CancellationToken ct);
    Task<bool> UpdateAsync(int id, UpdateTodoRequest request, CancellationToken ct);
    Task<bool> DeleteAsync(int id, CancellationToken ct);
}

// Exercise 1: an in-memory store. Thread-safe because the app is a singleton
// serving many concurrent requests.
public sealed class InMemoryTodoStore : ITodoStore
{
    private readonly ConcurrentDictionary<int, TodoResponse> _todos = new();
    private int _nextId;

    public Task<PagedResult<TodoResponse>> ListAsync(TodoQuery query, CancellationToken ct)
    {
        IEnumerable<TodoResponse> items = _todos.Values;

        if (query.Done is { } done) items = items.Where(t => t.IsDone == done);
        if (!string.IsNullOrWhiteSpace(query.Search))
            items = items.Where(t => t.Title.Contains(query.Search, StringComparison.OrdinalIgnoreCase));

        items = (query.Sort, query.Desc) switch
        {
            (TodoSort.Title, false) => items.OrderBy(t => t.Title, StringComparer.OrdinalIgnoreCase),
            (TodoSort.Title, true) => items.OrderByDescending(t => t.Title, StringComparer.OrdinalIgnoreCase),
            (TodoSort.DueOn, false) => items.OrderBy(t => t.DueOn ?? DateOnly.MaxValue),
            (TodoSort.DueOn, true) => items.OrderByDescending(t => t.DueOn ?? DateOnly.MinValue),
            (_, false) => items.OrderBy(t => t.Id),
            (_, true) => items.OrderByDescending(t => t.Id),
        };

        var filtered = items.ToList();
        var page = filtered.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToList();
        return Task.FromResult(new PagedResult<TodoResponse>(page, query.Page, query.PageSize, filtered.Count));
    }

    public Task<TodoResponse?> FindAsync(int id, CancellationToken ct) =>
        Task.FromResult(_todos.GetValueOrDefault(id));

    public Task<TodoResponse> AddAsync(CreateTodoRequest request, CancellationToken ct)
    {
        var todo = new TodoResponse(Interlocked.Increment(ref _nextId), request.Title.Trim(), false, request.DueOn);
        _todos[todo.Id] = todo;
        return Task.FromResult(todo);
    }

    public Task<bool> UpdateAsync(int id, UpdateTodoRequest request, CancellationToken ct)
    {
        if (!_todos.TryGetValue(id, out var existing)) return Task.FromResult(false);
        var updated = existing with { Title = request.Title.Trim(), IsDone = request.IsDone, DueOn = request.DueOn };
        return Task.FromResult(_todos.TryUpdate(id, updated, existing));
    }

    public Task<bool> DeleteAsync(int id, CancellationToken ct) =>
        Task.FromResult(_todos.TryRemove(id, out _));
}
