using L15.TodoApi;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddDbContext<TodoDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Todos")));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    // Applying migrations at startup is convenient on your own machine.
    // In shared environments, run a migration script or bundle from the deployment pipeline instead.
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<TodoDbContext>().Database.MigrateAsync();
}

app.MapTodoEndpoints();

app.Run();

public partial class Program;
