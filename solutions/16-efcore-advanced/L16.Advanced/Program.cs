using L16.Advanced;
using L16.Advanced.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ITenantContext, HeaderTenantContext>();
builder.Services.AddScoped<ICurrentUser, HeaderCurrentUser>();
builder.Services.AddScoped<AuditInterceptor>();

builder.Services.AddDbContext<AppDbContext>((sp, o) => o
    .UseSqlite(builder.Configuration.GetConnectionString("App") ?? "Data Source=advanced.db")
    .AddInterceptors(sp.GetRequiredService<AuditInterceptor>()));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

// This lesson uses EnsureCreated to stay focused on EF features; Lesson 15 shows migrations.
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.EnsureCreatedAsync();
    await OrderSeeder.SeedAsync(db, count: 2_000, DateTimeOffset.UtcNow);
}

app.MapAdvancedEndpoints();

app.Run();

public partial class Program;
