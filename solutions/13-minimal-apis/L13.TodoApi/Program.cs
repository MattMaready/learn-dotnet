using L13.TodoApi.Filters;
using L13.TodoApi.Middleware;
using L13.TodoApi.Todos;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddValidation();          // validates [Required], [Range] etc. on Minimal API parameters
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<ITodoStore, InMemoryTodoStore>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<RequestTimingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    // Exercise 5: list every endpoint (development only).
    app.MapGet("/debug/routes", (EndpointDataSource sources) =>
        sources.Endpoints.Select(e => e.DisplayName));
}

app.MapTodoEndpoints();

// Exercise 4: the tenant filter applied to a group.
var reports = app.MapGroup("/reports")
    .WithTags("Reports")
    .AddEndpointFilter<RequireTenantHeaderFilter>();

reports.MapGet("/summary", async (HttpContext http, ITodoStore store, CancellationToken ct) =>
{
    var all = await store.ListAsync(new TodoQuery(PageSize: 100), ct);
    return TypedResults.Ok(new
    {
        Tenant = http.Items["TenantId"],
        Total = all.TotalCount,
        Done = all.Items.Count(t => t.IsDone),
    });
});

// For exercise 2: an endpoint that throws, to see how middleware order affects logging.
app.MapGet("/boom", () => { throw new InvalidOperationException("Boom!"); });

app.Run();

public partial class Program;   // lets the integration tests use WebApplicationFactory<Program>
