using L17.SecureApi;
using L17.SecureApi.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddValidation();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<TodoStore>();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();

// --- Authentication: validate JWTs ---
// With a real identity provider you'd set o.Authority and o.Audience and stop there: the handler
// downloads the provider's signing keys itself. Here a dev key stands in for the provider.
builder.Services.Configure<DevTokenOptions>(builder.Configuration.GetSection(DevTokenOptions.SectionName));
builder.Services.AddSingleton(sp => sp.GetRequiredService<IOptions<DevTokenOptions>>().Value);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<DevTokenOptions>((o, dev) =>
    {
        o.MapInboundClaims = false;                         // keep "sub" and "roles" as-is
        o.TokenValidationParameters.ValidIssuer = dev.Issuer;
        o.TokenValidationParameters.ValidAudience = dev.Audience;
        o.TokenValidationParameters.IssuerSigningKey = dev.Key;
        o.TokenValidationParameters.NameClaimType = "name";
        o.TokenValidationParameters.RoleClaimType = "roles";
    });

// --- Authorization ---
builder.Services.AddAuthorizationBuilder()
    // Secure by default: every endpoint requires a signed-in user unless it says AllowAnonymous.
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
    .AddPolicy(Policies.Admin, p => p.RequireRole("Admin"))
    .AddPolicy(Policies.WorkingHoursOnly, p => p.AddRequirements(new WorkingHoursRequirement(new(8, 0), new(18, 0))));

builder.Services.AddSingleton<IAuthorizationHandler, WorkingHoursHandler>();
builder.Services.AddSingleton<IAuthorizationHandler, OrderAuthorizationHandler>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

app.MapTodoEndpoints();

app.MapGet("/health", () => "ok").AllowAnonymous();

if (app.Environment.IsDevelopment())
{
    // DEVELOPMENT ONLY: issue a token so you can try the API from todos.http.
    app.MapGet("/dev/token", (string user, string? roles, DevTokenOptions dev) =>
            DevTokens.Create(dev, user, roles?.Split(',', StringSplitOptions.RemoveEmptyEntries)))
        .AllowAnonymous();
}

app.Run();

public partial class Program;
