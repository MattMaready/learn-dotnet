# Lesson 17: Authentication and Authorization

**Goal:** Secure ASP.NET Core applications: understand authentication schemes (cookies, JWT bearer, OpenID Connect), use ASP.NET Core Identity when you own the user store, and implement fine-grained authorization with policies and resource-based checks.

**Prerequisites:** Lesson 16
**Time:** about 5 hours

---

## 1. Concepts

- **Authentication (AuthN):** *who are you?* Produces a `ClaimsPrincipal` (the user) with **claims** (key/value facts: `sub`, `email`, `role`, `tenant_id`, ...).
- **Authorization (AuthZ):** *are you allowed to do this?* Evaluates policies against the `ClaimsPrincipal` (and possibly the resource).
- **Authentication scheme:** a named handler that knows how to authenticate a request (cookie, JWT bearer, OIDC, API key, certificate, Windows).

In the pipeline:

```csharp
app.UseAuthentication();   // reads the cookie/token and sets HttpContext.User
app.UseAuthorization();    // enforces [Authorize] / RequireAuthorization()
```

(Both are added automatically by `WebApplication` when the services are registered, but explicit is clearer.)

### Which approach for which app?

| App type | Recommended |
|---|---|
| Server-rendered web app (Razor Pages, MVC, Blazor Server) | **OpenID Connect** to an identity provider + **cookie** session |
| SPA (React/Angular) + your API, same site | **BFF pattern**: the backend does OIDC and holds tokens; browser gets a secure cookie |
| API called by other services / mobile apps | **JWT bearer** tokens issued by an identity provider |
| Service-to-service | OAuth2 **client credentials** or **managed identity**; mTLS in some environments |
| You must own the user database (passwords, passkeys) | **ASP.NET Core Identity** |

**Enterprise reality:** most companies use an external **identity provider (IdP)**: Microsoft Entra ID (formerly Azure AD), Entra External ID, Okta, Auth0, Keycloak, or Duende IdentityServer. Your app trusts tokens from it rather than storing passwords itself. That's the safest default.

---

## 2. JWT bearer authentication for APIs

```powershell
dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer
```

```csharp
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.Authority = "https://login.microsoftonline.com/<tenant-id>/v2.0";   // your IdP
        o.Audience = "api://contoso-orders";                                // this API's identifier
        o.TokenValidationParameters.NameClaimType = "name";
        o.MapInboundClaims = false;   // keep original claim names like "sub" and "roles"
    });

builder.Services.AddAuthorization();
```

The handler downloads the IdP's signing keys from its metadata endpoint and validates every token's signature, issuer, audience, and lifetime. You never handle signing keys yourself.

Clients send: `Authorization: Bearer eyJhbGciOi...`

For Entra ID specifically, **Microsoft.Identity.Web** wraps this with `builder.Services.AddMicrosoftIdentityWebApiAuthentication(builder.Configuration);`.

### Local development tokens

You don't need a real IdP to develop:

```powershell
dotnet user-jwts create --role admin --claim tenant_id=contoso
```

This configures your project to accept locally signed tokens in Development and prints a token to use in your `.http` file.

### Protecting endpoints

```csharp
var orders = app.MapGroup("/orders").RequireAuthorization();          // must be authenticated

orders.MapGet("/", ...);
orders.MapDelete("/{id}", ...).RequireAuthorization("CanManageOrders"); // specific policy
app.MapGet("/health", ...).AllowAnonymous();

// Controllers
[Authorize]
public sealed class OrdersController : ControllerBase
{
    [Authorize(Policy = "CanManageOrders")]
    [HttpDelete("{id}")] public IActionResult Delete(Guid id) => ...;
}
```

Make **authenticated the default** so nothing is accidentally public:

```csharp
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
```

---

## 3. Policies

Avoid scattering `if (user.IsInRole("Admin"))` checks. Define named **policies** once:

```csharp
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("CanManageOrders", p => p.RequireRole("OrderAdmin", "Admin"))
    .AddPolicy("EuStaff", p => p.RequireClaim("region", "eu").RequireAuthenticatedUser())
    .AddPolicy("ScopeOrdersWrite", p => p.RequireClaim("scp", "orders.write"))
    .AddPolicy("Adult", p => p.AddRequirements(new MinimumAgeRequirement(18)));
```

### Custom requirements and handlers

```csharp
public sealed record MinimumAgeRequirement(int Age) : IAuthorizationRequirement;

public sealed class MinimumAgeHandler(TimeProvider time) : AuthorizationHandler<MinimumAgeRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, MinimumAgeRequirement req)
    {
        var dob = context.User.FindFirst("birthdate")?.Value;
        if (DateOnly.TryParse(dob, out var birth))
        {
            var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
            var age = today.Year - birth.Year - (today < birth.AddYears(today.Year - birth.Year) ? 1 : 0);
            if (age >= req.Age) context.Succeed(req);
        }
        return Task.CompletedTask;
    }
}

builder.Services.AddSingleton<IAuthorizationHandler, MinimumAgeHandler>();
```

---

## 4. Resource-based authorization

Policies on endpoints answer "can this user call this endpoint?" Often the real question is "can this user act on **this specific order**?" That requires loading the resource first.

```csharp
public sealed class OrderAuthorizationHandler
    : AuthorizationHandler<OperationAuthorizationRequirement, Order>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext ctx,
        OperationAuthorizationRequirement op, Order order)
    {
        var userId = ctx.User.FindFirst("sub")?.Value;

        if (ctx.User.IsInRole("Admin")) ctx.Succeed(op);
        else if (op.Name == "Read" && order.CustomerUserId == userId) ctx.Succeed(op);
        else if (op.Name == "Cancel" && order.CustomerUserId == userId && order.Status == OrderStatus.Pending) ctx.Succeed(op);

        return Task.CompletedTask;
    }
}

public static class OrderOperations
{
    public static readonly OperationAuthorizationRequirement Read = new() { Name = "Read" };
    public static readonly OperationAuthorizationRequirement Cancel = new() { Name = "Cancel" };
}

// In the endpoint
app.MapPost("/orders/{id:guid}/cancel", async Task<Results<NoContent, NotFound, ForbidHttpResult>> (
    Guid id, ClaimsPrincipal user, IAuthorizationService authz, OrdersDbContext db, CancellationToken ct) =>
{
    var order = await db.Orders.FindAsync([id], ct);
    if (order is null) return TypedResults.NotFound();

    var result = await authz.AuthorizeAsync(user, order, OrderOperations.Cancel);
    if (!result.Succeeded) return TypedResults.Forbid();

    order.Cancel();
    await db.SaveChangesAsync(ct);
    return TypedResults.NoContent();
});
```

**Insecure direct object reference (IDOR)** — letting user A read user B's order by changing the ID in the URL — is one of the most common API vulnerabilities. Resource-based checks (or always filtering queries by the current user/tenant) prevent it.

### Accessing the current user in services

Don't pass `HttpContext` deep into your application. Wrap it:

```csharp
public interface ICurrentUser { string? Id { get; } bool IsInRole(string role); string? TenantId { get; } }

internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;
    public string? Id => User?.FindFirst("sub")?.Value;
    public string? TenantId => User?.FindFirst("tenant_id")?.Value;
    public bool IsInRole(string role) => User?.IsInRole(role) ?? false;
}

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
```

---

## 5. Web apps: OpenID Connect + cookies

For server-rendered apps (and the BFF pattern), the app redirects users to the IdP to sign in, then keeps a **cookie** session:

```csharp
builder.Services.AddAuthentication(o =>
    {
        o.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        o.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
    })
    .AddCookie(o =>
    {
        o.Cookie.HttpOnly = true;
        o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
    })
    .AddOpenIdConnect(o =>
    {
        o.Authority = builder.Configuration["Oidc:Authority"];
        o.ClientId = builder.Configuration["Oidc:ClientId"];
        o.ClientSecret = builder.Configuration["Oidc:ClientSecret"];   // from a vault, never in source
        o.ResponseType = "code";        // authorization code flow + PKCE
        o.SaveTokens = true;            // keep access/refresh tokens to call downstream APIs
        o.Scope.Add("orders.read");
        o.MapInboundClaims = false;
    });
```

**Antiforgery**: cookie-authenticated apps must protect state-changing requests from CSRF. Razor Pages/MVC/Blazor forms include tokens automatically; Minimal API form endpoints validate them when you call `app.UseAntiforgery()`.

---

## 6. ASP.NET Core Identity

When you must store users yourself, **don't** write your own password handling. Use Identity, which handles hashing, lockout, two-factor, email confirmation, external logins, and (new in .NET 10) **passkeys** (WebAuthn/FIDO2).

```csharp
builder.Services.AddDbContext<AppIdentityDbContext>(o => o.UseSqlServer(cs));

builder.Services.AddIdentityApiEndpoints<IdentityUser>(o =>
    {
        o.Password.RequiredLength = 12;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.User.RequireUniqueEmail = true;
        o.SignIn.RequireConfirmedEmail = true;
    })
    .AddEntityFrameworkStores<AppIdentityDbContext>();

app.MapGroup("/account").MapIdentityApi<IdentityUser>();   // /register, /login, /refresh, /manage/2fa ...

public sealed class AppIdentityDbContext(DbContextOptions<AppIdentityDbContext> o)
    : IdentityDbContext<IdentityUser>(o);
```

For server-rendered UIs, the **Blazor Web App** template with *"Individual Accounts"* scaffolds a complete Identity UI including passkey support.

---

## 7. Security checklist for every ASP.NET Core app

- [ ] HTTPS everywhere; HSTS in production.
- [ ] Fallback policy requires authentication; anonymous endpoints are explicit.
- [ ] Resource-based authorization or user/tenant filtering for every data access (no IDOR).
- [ ] Secrets in a vault or managed identity, never in `appsettings.json` or Git.
- [ ] Validate all input; use parameterized queries (EF does).
- [ ] Don't expose entities (over-posting); use DTOs.
- [ ] CORS restricted to known origins; never `AllowAnyOrigin()` with credentials.
- [ ] Cookies: `HttpOnly`, `Secure`, `SameSite`. Antiforgery on cookie-authenticated forms.
- [ ] Rate limiting on login and expensive endpoints (Lesson 24).
- [ ] Security headers (CSP, `X-Content-Type-Options`, `Referrer-Policy`) via middleware or reverse proxy.
- [ ] Generic error messages in production; no stack traces.
- [ ] Dependencies scanned (`dotnet list package --vulnerable`).
- [ ] Log security events (failed logins, authorization failures) without logging secrets or tokens.
- [ ] Review against the **OWASP Top 10** and **OWASP API Security Top 10**.

> **Coming from Spring Security:** policies ≈ `@PreAuthorize` expressions, but defined centrally; `IAuthorizationHandler` ≈ custom `PermissionEvaluator`; resource-based authorization ≈ ACL/`hasPermission(obj, 'read')`.
>
> **Coming from Node (Passport):** authentication schemes ≈ Passport strategies; policies replace hand-rolled middleware checks.

---

## Exercises

> **Worked solutions:** [solutions/17-auth](solutions/17-auth/README.md). Try each exercise yourself before you look.

1. **Secure the Todo API:** Require authentication by default with a fallback policy. Use `dotnet user-jwts` to create tokens for two users. Store an `OwnerId` (the `sub` claim) on each todo and make sure users only see and modify their own todos. Prove it with `.http` requests.
2. **Policies:** Add an `Admin` role that can see everyone's todos via `GET /admin/todos`. Add a custom requirement `WorkingHoursRequirement` that blocks deletes outside 8:00–18:00 using `TimeProvider`. Unit test the handler.
3. **Resource-based:** Implement `OrderAuthorizationHandler` and unit test every branch by constructing `ClaimsPrincipal`s in tests.
4. **Real IdP:** Register an app in Microsoft Entra ID (free tier) or run **Keycloak** in Docker. Protect your API with JWT bearer tokens from it and call the API with a token obtained via the client credentials flow.
5. **Identity with passkeys:** Create a new Blazor Web App with Individual Accounts in Visual Studio 2026. Register a user and add a passkey. Read through the generated code to see how Identity is wired up.

## Check yourself

1. What's the difference between authentication and authorization? What does each produce or consume?
2. Why is OIDC + cookies preferred over storing JWTs in browser `localStorage` for web apps?
3. What is a fallback authorization policy and why set one?
4. What is IDOR, and how do resource-based authorization handlers prevent it?
5. When would you use ASP.NET Core Identity instead of an external identity provider?

## Further reading

- Authentication overview: https://learn.microsoft.com/aspnet/core/security/authentication/
- Policy-based authorization: https://learn.microsoft.com/aspnet/core/security/authorization/policies
- Resource-based authorization: https://learn.microsoft.com/aspnet/core/security/authorization/resourcebased
- Identity and passkeys: https://learn.microsoft.com/aspnet/core/security/authentication/identity
- OWASP API Security Top 10: https://owasp.org/API-Security/
