using L18.Portal.Auth;
using L18.Portal.Components;
using L18.Portal.Data;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Exercise 1: a DbContext FACTORY, not a scoped DbContext (Blazor Server circuits are long-lived).
builder.Services.AddDbContextFactory<PortalDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Portal") ?? "Data Source=portal.db"));
builder.Services.AddScoped<OrderService>();

// Exercise 4: authorization for <AuthorizeView>. The demo provider stands in for real sign-in.
builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<AuthenticationStateProvider, DemoAuthenticationStateProvider>();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<PortalDbContext>>();
    await using var db = await factory.CreateDbContextAsync();
    await PortalSeeder.SeedAsync(db);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

public partial class Program;
