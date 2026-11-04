using System.ComponentModel.DataAnnotations;

namespace L13.TodoApi.Todos;

// API contracts (DTOs), kept separate from the stored model.
public sealed record CreateTodoRequest([Required, StringLength(200, MinimumLength = 1)] string Title, DateOnly? DueOn);

public sealed record UpdateTodoRequest([Required, StringLength(200, MinimumLength = 1)] string Title, bool IsDone, DateOnly? DueOn);

public sealed record TodoResponse(int Id, string Title, bool IsDone, DateOnly? DueOn);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public enum TodoSort { Id, Title, DueOn }

// Bound from the query string with [AsParameters]: /todos?page=2&pageSize=10&done=false&search=milk&sort=Title&desc=true
public sealed record TodoQuery(
    [Range(1, int.MaxValue)] int Page = 1,
    [Range(1, 100)] int PageSize = 20,
    bool? Done = null,
    string? Search = null,
    TodoSort Sort = TodoSort.Id,
    bool Desc = false);
