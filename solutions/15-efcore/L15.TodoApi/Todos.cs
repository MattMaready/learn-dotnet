using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace L15.TodoApi;

// Exercise 1: the Lesson 13 Todo API, now stored with EF Core + SQLite.

// --- Entity (the stored model) ---
public sealed class TodoItem
{
    public int Id { get; private set; }
    public required string Title { get; set; }
    public bool IsDone { get; set; }
    public DateOnly? DueOn { get; set; }
    public DateTime CreatedUtc { get; private set; } = DateTime.UtcNow;
}

// --- DbContext ---
public sealed class TodoDbContext(DbContextOptions<TodoDbContext> options) : DbContext(options)
{
    public DbSet<TodoItem> Todos => Set<TodoItem>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<TodoItem>(e =>
        {
            e.Property(t => t.Title).HasMaxLength(200);
            e.HasIndex(t => t.IsDone);
        });
    }
}

// --- API contracts (unchanged from Lesson 13) ---
public sealed record CreateTodoRequest([Required, StringLength(200, MinimumLength = 1)] string Title, DateOnly? DueOn);
public sealed record UpdateTodoRequest([Required, StringLength(200, MinimumLength = 1)] string Title, bool IsDone, DateOnly? DueOn);
public sealed record TodoResponse(int Id, string Title, bool IsDone, DateOnly? DueOn);
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
public sealed record TodoQuery([Range(1, int.MaxValue)] int Page = 1, [Range(1, 100)] int PageSize = 20, bool? Done = null, string? Search = null);

// --- Endpoints: DbContext used directly; reads are projected, so nothing is tracked ---
public static class TodoEndpoints
{
    public static void MapTodoEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/todos").WithTags("Todos");

        group.MapGet("/", async ([AsParameters] TodoQuery q, TodoDbContext db, CancellationToken ct) =>
        {
            var query = db.Todos.AsQueryable();
            if (q.Done is { } done) query = query.Where(t => t.IsDone == done);
            if (!string.IsNullOrWhiteSpace(q.Search)) query = query.Where(t => t.Title.Contains(q.Search));

            var total = await query.CountAsync(ct);
            var items = await query
                .OrderBy(t => t.Id)
                .Skip((q.Page - 1) * q.PageSize)
                .Take(q.PageSize)
                .Select(t => new TodoResponse(t.Id, t.Title, t.IsDone, t.DueOn))
                .ToListAsync(ct);
            return TypedResults.Ok(new PagedResult<TodoResponse>(items, q.Page, q.PageSize, total));
        });

        group.MapGet("/{id:int}", async Task<Results<Ok<TodoResponse>, NotFound>> (int id, TodoDbContext db, CancellationToken ct) =>
            await db.Todos.Where(t => t.Id == id)
                .Select(t => new TodoResponse(t.Id, t.Title, t.IsDone, t.DueOn))
                .SingleOrDefaultAsync(ct) is { } todo
                ? TypedResults.Ok(todo)
                : TypedResults.NotFound())
            .WithName("GetTodo");

        group.MapPost("/", async (CreateTodoRequest request, TodoDbContext db, CancellationToken ct) =>
        {
            var item = new TodoItem { Title = request.Title.Trim(), DueOn = request.DueOn };
            db.Todos.Add(item);
            await db.SaveChangesAsync(ct);
            return TypedResults.CreatedAtRoute(new TodoResponse(item.Id, item.Title, item.IsDone, item.DueOn), "GetTodo", new { id = item.Id });
        });

        group.MapPut("/{id:int}", async Task<Results<NoContent, NotFound>> (int id, UpdateTodoRequest request, TodoDbContext db, CancellationToken ct) =>
        {
            var item = await db.Todos.FindAsync([id], ct);
            if (item is null) return TypedResults.NotFound();
            item.Title = request.Title.Trim();       // change tracking turns these into an UPDATE
            item.IsDone = request.IsDone;
            item.DueOn = request.DueOn;
            await db.SaveChangesAsync(ct);
            return TypedResults.NoContent();
        });

        group.MapDelete("/{id:int}", async Task<Results<NoContent, NotFound>> (int id, TodoDbContext db, CancellationToken ct) =>
            await db.Todos.Where(t => t.Id == id).ExecuteDeleteAsync(ct) == 1
                ? TypedResults.NoContent()
                : TypedResults.NotFound());
    }
}
