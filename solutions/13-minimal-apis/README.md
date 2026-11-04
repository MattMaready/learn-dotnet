# Lesson 13 solutions

Run the API with `dotnet run --project L13.TodoApi` (or F5 in Visual Studio), then open [todos.http](L13.TodoApi/todos.http) and send requests.

| Exercise | Where |
|---|---|
| 1. Todo API with filtering, paging and sorting | [Todos/](L13.TodoApi/Todos) (`TodoQuery` is bound with `[AsParameters]`) |
| 2. Correlation and timing middleware | [Middleware/](L13.TodoApi/Middleware). The comment in `RequestTimingMiddleware.cs` explains what changes when you move it before `UseExceptionHandler`. Call `/boom` to see it. |
| 3. Unit-test typed results | [TodoEndpointUnitTests.cs](L13.TodoApi.Tests/TodoEndpointUnitTests.cs) |
| 4. Tenant header endpoint filter | [RequireTenantHeaderFilter.cs](L13.TodoApi/Filters/RequireTenantHeaderFilter.cs), applied to the `/reports` group in [Program.cs](L13.TodoApi/Program.cs) |
| 5. List routes | `/debug/routes` in [Program.cs](L13.TodoApi/Program.cs) (Development only) |

[TodoApiIntegrationTests.cs](L13.TodoApi.Tests/TodoApiIntegrationTests.cs) previews Lesson 23 by testing the running app over HTTP.
