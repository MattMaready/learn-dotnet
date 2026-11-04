# Lesson 13: ASP.NET Core Fundamentals and Minimal APIs

**Goal:** Understand how ASP.NET Core processes HTTP requests (hosting, the middleware pipeline, routing, endpoints) and build a clean, well-organized HTTP API with Minimal APIs.

**Prerequisites:** Lesson 12
**Time:** about 4 hours

---

## 1. Create the project

Visual Studio: **New Project > ASP.NET Core Web API**. Uncheck *"Use controllers"* to get Minimal APIs. Check *"Enable OpenAPI support"*.

CLI: `dotnet new webapi -n Contoso.Todo.Api`

```csharp
// Program.cs
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();          // serves /openapi/v1.json
}

app.UseHttpsRedirection();

app.MapGet("/hello/{name}", (string name) => $"Hello, {name}!");

app.Run();
```

Press `F5`. Visual Studio launches **Kestrel** (the cross-platform, high-performance web server built into ASP.NET Core). Try `https://localhost:<port>/hello/Ada`.

Visual Studio tip: add an **`.http` file** (Add > New Item > HTTP File) to send requests from the editor:

```http
@baseUrl = https://localhost:7001

GET {{baseUrl}}/hello/Ada
###
POST {{baseUrl}}/todos
Content-Type: application/json

{ "title": "Learn ASP.NET Core" }
```

The **Endpoints Explorer** (View > Other Windows > Endpoints Explorer) lists every endpoint and can generate requests for you.

---

## 2. The two phases of `Program.cs`

1. **Builder phase** (`WebApplication.CreateBuilder`): register services in DI, configure options. Everything from Lesson 12.
2. **App phase** (`builder.Build()` onward): configure the **middleware pipeline** and **map endpoints**.

---

## 3. The middleware pipeline

Every request flows through a chain of **middleware** components. Each one can inspect/modify the request, call the next one, and then inspect/modify the response on the way back out.

```
Request ─▶ ExceptionHandler ─▶ HTTPS ─▶ Static files ─▶ Routing ─▶ CORS ─▶ AuthN ─▶ AuthZ ─▶ RateLimiter ─▶ Endpoint
Response ◀────────────────────────────────────────────────────────────────────────────────────────────────────┘
```

**Order matters.** The recommended order:

```csharp
app.UseExceptionHandler();        // 1. catch everything below it
app.UseHsts();                    //    (production)
app.UseHttpsRedirection();
app.UseStaticFiles();             //    (if serving files; or MapStaticAssets())
app.UseRouting();                 // 2. (implicit if omitted) chooses the endpoint
app.UseCors();
app.UseAuthentication();          // 3. who are you?
app.UseAuthorization();           // 4. are you allowed?
app.UseRateLimiter();
app.UseOutputCache();
app.MapEndpoints...;              // 5. run the endpoint
```

### Writing your own middleware

Inline:

```csharp
app.Use(async (context, next) =>
{
    var started = Stopwatch.GetTimestamp();
    await next(context);
    var elapsed = Stopwatch.GetElapsedTime(started);
    context.RequestServices.GetRequiredService<ILogger<Program>>()
        .LogInformation("{Method} {Path} -> {Status} in {Elapsed:F1} ms",
            context.Request.Method, context.Request.Path, context.Response.StatusCode, elapsed.TotalMilliseconds);
});
```

As a class (preferred for anything non-trivial):

```csharp
public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    private const string Header = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context)
    {
        var id = context.Request.Headers[Header].FirstOrDefault() ?? Guid.NewGuid().ToString("n");
        context.Response.Headers[Header] = id;

        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = id }))
        {
            await next(context);
        }
    }
}

app.UseMiddleware<CorrelationIdMiddleware>();
```

Middleware is constructed **once** (singleton). Inject scoped services as parameters of `InvokeAsync`, not the constructor.

---

## 4. Routing and Minimal API endpoints

```csharp
app.MapGet("/todos", ...);
app.MapGet("/todos/{id:int}", ...);        // route constraint: int
app.MapPost("/todos", ...);
app.MapPut("/todos/{id:int}", ...);
app.MapPatch("/todos/{id:int}", ...);
app.MapDelete("/todos/{id:int}", ...);
```

Common route constraints: `int`, `guid`, `long`, `bool`, `datetime`, `alpha`, `minlength(3)`, `range(1,100)`, `regex(...)`. Optional parameter: `{page?}`. Catch-all: `{*path}`.

### Parameter binding

Minimal APIs infer where each handler parameter comes from:

| Source | Example | Inferred when |
|---|---|---|
| Route | `int id` | name matches a route parameter |
| Query string | `int page = 1` | simple type not in the route |
| Body (JSON) | `CreateTodo request` | complex type on POST/PUT/PATCH |
| Header | `[FromHeader(Name = "X-Api-Version")] string v` | explicit |
| Services | `ITodoStore store` | registered in DI |
| Special | `HttpContext`, `CancellationToken`, `ClaimsPrincipal`, `IFormFile` | always |
| Grouped | `[AsParameters] TodoQuery query` | bind a record's properties from several sources |

```csharp
public record TodoQuery(int Page = 1, int PageSize = 20, bool? Done = null, string? Search = null);

app.MapGet("/todos", ([AsParameters] TodoQuery q, ITodoStore store, CancellationToken ct) => ...);
```

### Results: use `TypedResults`

Return `TypedResults.*` and declare the possible results in the return type. This gives compile-time checking, easy unit testing, and accurate OpenAPI docs automatically.

```csharp
app.MapGet("/todos/{id:int}",
    async Task<Results<Ok<Todo>, NotFound>> (int id, ITodoStore store, CancellationToken ct) =>
        await store.FindAsync(id, ct) is { } todo
            ? TypedResults.Ok(todo)
            : TypedResults.NotFound());
```

Common results: `Ok`, `Created`, `CreatedAtRoute`, `NoContent`, `BadRequest`, `NotFound`, `Conflict`, `ValidationProblem`, `Problem`, `Unauthorized`, `Forbid`, `File`, `Stream`, `Redirect`, `ServerSentEvents` (new in .NET 10).

---

## 5. A complete, organized Minimal API

As soon as there's more than a handful of endpoints, **don't** put them all in `Program.cs`. Use **route groups** and one static class per feature.

`Todos/TodoEndpoints.cs`:

```csharp
namespace Contoso.Todo.Api.Todos;

public static class TodoEndpoints
{
    public static IEndpointRouteBuilder MapTodoEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/todos")
            .WithTags("Todos");

        group.MapGet("/", GetAll).WithName("GetTodos");
        group.MapGet("/{id:int}", GetById).WithName("GetTodo");
        group.MapPost("/", Create);
        group.MapPut("/{id:int}", Update);
        group.MapDelete("/{id:int}", Delete);

        return routes;
    }

    private static async Task<Ok<PagedResult<TodoResponse>>> GetAll(
        [AsParameters] TodoQuery query, ITodoStore store, CancellationToken ct) =>
        TypedResults.Ok(await store.ListAsync(query, ct));

    private static async Task<Results<Ok<TodoResponse>, NotFound>> GetById(
        int id, ITodoStore store, CancellationToken ct) =>
        await store.FindAsync(id, ct) is { } todo
            ? TypedResults.Ok(todo)
            : TypedResults.NotFound();

    private static async Task<Results<CreatedAtRoute<TodoResponse>, ValidationProblem>> Create(
        CreateTodoRequest request, ITodoStore store, CancellationToken ct)
    {
        var created = await store.AddAsync(request, ct);
        return TypedResults.CreatedAtRoute(created, "GetTodo", new { id = created.Id });
    }

    private static async Task<Results<NoContent, NotFound>> Update(
        int id, UpdateTodoRequest request, ITodoStore store, CancellationToken ct) =>
        await store.UpdateAsync(id, request, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> Delete(
        int id, ITodoStore store, CancellationToken ct) =>
        await store.DeleteAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
}
```

`Todos/TodoContracts.cs` (the API's **DTOs**, separate from internal models):

```csharp
public sealed record CreateTodoRequest([Required, StringLength(200)] string Title, DateOnly? DueOn);
public sealed record UpdateTodoRequest([Required, StringLength(200)] string Title, bool IsDone, DateOnly? DueOn);
public sealed record TodoResponse(int Id, string Title, bool IsDone, DateOnly? DueOn);
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
```

`Program.cs` stays small:

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddValidation();                   // .NET 10: validates DataAnnotations on Minimal API params
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<ITodoStore, InMemoryTodoStore>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.MapTodoEndpoints();

app.Run();

public partial class Program;   // makes Program visible to integration tests (Lesson 23)
```

### Endpoint filters

Filters run around a single endpoint or group: a lightweight middleware scoped to specific endpoints.

```csharp
group.AddEndpointFilter(async (ctx, next) =>
{
    var logger = ctx.HttpContext.RequestServices.GetRequiredService<ILogger<Program>>();
    logger.LogDebug("Calling {Path}", ctx.HttpContext.Request.Path);
    return await next(ctx);
});
```

---

## 6. JSON serialization

ASP.NET Core uses **System.Text.Json**. Defaults: camelCase property names, case-insensitive reading for web.

```csharp
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());  // enums as strings
    o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});
```

---

## 7. Static files, CORS, and environments

```csharp
app.MapStaticAssets();            // serves wwwroot with compression + fingerprinting (.NET 9+)

builder.Services.AddCors(o => o.AddPolicy("spa", p =>
    p.WithOrigins("https://app.contoso.com").AllowAnyHeader().AllowAnyMethod()));
app.UseCors("spa");

if (app.Environment.IsProduction()) app.UseHsts();
```

---

## 8. Kestrel, hosting, and URLs

- Kestrel listens on URLs from `launchSettings.json` in development, or `ASPNETCORE_URLS` / `ASPNETCORE_HTTP_PORTS` in production (containers default to port 8080).
- In production, Kestrel commonly runs behind a reverse proxy or load balancer (Azure App Service, Kubernetes ingress, YARP, nginx). Add `app.UseForwardedHeaders()` so the app sees the original scheme and client IP.
- On Windows you can also host in IIS (in-process). Cross-platform deployments typically use containers (Lesson 25).

> **Coming from Express/Fastify:** `app.Use` ≈ `app.use`, Minimal APIs ≈ route handlers, route groups ≈ routers. DI replaces `req.locals` hacks.
>
> **Coming from Spring:** middleware ≈ servlet filters, Minimal APIs ≈ functional routes (`RouterFunction`); controllers (next lesson) ≈ `@RestController`.
>
> **Coming from FastAPI/Flask:** Minimal APIs feel very similar to FastAPI: typed parameters, automatic OpenAPI, DI.

---

## Exercises

> **Worked solutions:** [solutions/13-minimal-apis](solutions/13-minimal-apis/README.md). Try each exercise yourself before you look.

1. **Todo API:** Implement `ITodoStore` with an in-memory `ConcurrentDictionary`. Support filtering (`done`, `search`), paging, and sorting via `[AsParameters]`. Exercise every endpoint from an `.http` file.
2. **Middleware:** Implement `CorrelationIdMiddleware` and a request-timing middleware. Verify the order by logging in each. Move timing *before* and *after* `UseExceptionHandler` and observe the difference when an endpoint throws.
3. **Typed results unit tests:** Unit test the `GetById` handler directly (it's just a static method!) by passing a fake `ITodoStore`. Assert the result is `Ok<TodoResponse>` or `NotFound` using pattern matching on `result.Result`.
4. **Endpoint filter:** Write an endpoint filter that rejects requests missing an `X-Tenant-Id` header with `400 Bad Request`, apply it to a group, and test it.
5. **Explore the pipeline:** Add `app.MapGet("/debug/routes", (EndpointDataSource es) => es.Endpoints.Select(e => e.DisplayName))` (development only) and examine your endpoints.

## Check yourself

1. What happens in the builder phase versus the app phase of `Program.cs`?
2. Why does middleware order matter? Where must `UseAuthentication` go relative to `UseAuthorization`?
3. How do Minimal APIs decide whether a parameter comes from the route, query, body, or DI?
4. What are three benefits of `TypedResults` and `Results<...>` return types?
5. How do you keep `Program.cs` small as an API grows?

## Further reading

- ASP.NET Core fundamentals: https://learn.microsoft.com/aspnet/core/fundamentals/
- Minimal APIs: https://learn.microsoft.com/aspnet/core/fundamentals/minimal-apis/overview
- Middleware: https://learn.microsoft.com/aspnet/core/fundamentals/middleware/
- What's new in ASP.NET Core 10: https://learn.microsoft.com/aspnet/core/release-notes/aspnetcore-10.0
