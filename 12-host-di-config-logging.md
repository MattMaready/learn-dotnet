# Lesson 12: The Generic Host: Dependency Injection, Configuration, Logging, and Options

**Goal:** Learn the application infrastructure every modern .NET app is built on: the **Generic Host**. It wires together dependency injection, configuration, logging, and app lifetime. ASP.NET Core, worker services, and Aspire all build on it, so understanding it here makes the web lessons much easier.

**Prerequisites:** Lesson 11
**Time:** about 4 hours

---

## 1. The Generic Host

Create a worker project: `dotnet new worker -n Contoso.Worker` (or **Worker Service** in Visual Studio).

```csharp
// Program.cs
var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
```

`Host.CreateApplicationBuilder` sets up, by default:
- **Configuration** from `appsettings.json`, `appsettings.{Environment}.json`, user secrets (in Development), environment variables, and command-line args.
- **Logging** to the console and debug output.
- **Dependency injection** container.
- **Lifetime** management (graceful shutdown on Ctrl+C / SIGTERM).

ASP.NET Core's `WebApplication.CreateBuilder(args)` does all of the above plus the web server. Everything in this lesson applies to web apps unchanged.

---

## 2. Dependency injection (DI)

DI means a class **declares** what it needs (in its constructor) and the **container** supplies it. This decouples classes from concrete implementations, makes testing easy, and centralizes object lifetime management.

```csharp
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken ct = default);
}

public sealed class SmtpEmailSender(ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        logger.LogInformation("Sending '{Subject}' to {To}", subject, to);
        return Task.CompletedTask;
    }
}

public sealed class WelcomeService(IEmailSender email)
{
    public Task WelcomeAsync(string address, CancellationToken ct) =>
        email.SendAsync(address, "Welcome!", "Thanks for joining.", ct);
}

// Registration
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<WelcomeService>();
```

### Lifetimes: the most important DI concept

| Lifetime | One instance per... | Use for |
|---|---|---|
| **Singleton** | application | Stateless services, caches, configuration, `HttpClient` handlers, thread-safe things |
| **Scoped** | scope (in ASP.NET Core: **per HTTP request**) | `DbContext`, unit of work, per-request state, most business services |
| **Transient** | every time it's requested | Lightweight, stateless, cheap objects |

**Captive dependency bug:** a singleton must never depend on a scoped service. The scoped object (e.g., a `DbContext`) would live forever and be shared across requests and threads. The container detects this in Development (`ValidateScopes`), and you should turn on validation always:

```csharp
// Generic Host (HostApplicationBuilder)
builder.ConfigureContainer(new DefaultServiceProviderFactory(new ServiceProviderOptions
{
    ValidateScopes = true,
    ValidateOnBuild = true,   // fail at startup if a registration can't be resolved
}));

// ASP.NET Core (WebApplicationBuilder) equivalent
builder.Host.UseDefaultServiceProvider(o =>
{
    o.ValidateScopes = true;
    o.ValidateOnBuild = true;
});
```

### Registration patterns

```csharp
// Interface -> implementation
services.AddScoped<IOrderRepository, SqlOrderRepository>();

// Factory
services.AddSingleton<IClock>(sp => new SystemClock(sp.GetRequiredService<TimeProvider>()));

// Instance
services.AddSingleton(TimeProvider.System);

// Multiple implementations: inject IEnumerable<T> to get all
services.AddScoped<IDiscountRule, LoyaltyDiscount>();
services.AddScoped<IDiscountRule, SeasonalDiscount>();
public sealed class PricingEngine(IEnumerable<IDiscountRule> rules) { ... }

// Try* methods: register only if nothing else is registered (great for libraries)
services.TryAddSingleton<IEmailSender, NullEmailSender>();

// Keyed services: choose an implementation by key
services.AddKeyedSingleton<IStorage, BlobStorage>("blob");
services.AddKeyedSingleton<IStorage, LocalStorage>("local");
public sealed class Exporter([FromKeyedServices("blob")] IStorage storage) { ... }

// Open generics
services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
```

### Organizing registrations

As apps grow, group registrations into extension methods per module/layer:

```csharp
public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddScoped<IOrderRepository, SqlOrderRepository>();
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        return services;
    }
}

// Program.cs
builder.Services.AddApplication().AddInfrastructure(builder.Configuration);
```

### Creating scopes manually

Singletons (like hosted services) that need scoped services must create a scope:

```csharp
public sealed class NightlyCleanup(IServiceScopeFactory scopes, ILogger<NightlyCleanup> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
        do
        {
            await using var scope = scopes.CreateAsyncScope();
            var repo = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
            var removed = await repo.DeleteAbandonedCartsAsync(stoppingToken);
            logger.LogInformation("Removed {Count} abandoned carts", removed);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
```

**Avoid the service locator anti-pattern** (calling `GetService` all over your code). Only infrastructure code like the above should touch `IServiceProvider` directly.

The built-in container covers most needs. Some teams add **Scrutor** for assembly scanning and decorators.

---

## 3. Configuration

Configuration is a layered set of key/value sources. **Later sources override earlier ones.**

1. `appsettings.json`
2. `appsettings.{Environment}.json` (e.g., `appsettings.Development.json`)
3. User secrets (Development only)
4. Environment variables
5. Command-line arguments

`appsettings.json`:

```json
{
  "ConnectionStrings": {
    "Orders": "Server=localhost;Database=Orders;Trusted_Connection=True;TrustServerCertificate=True"
  },
  "Email": {
    "SmtpHost": "smtp.contoso.com",
    "Port": 587,
    "From": "noreply@contoso.com"
  },
  "Features": {
    "NewCheckout": false
  }
}
```

Reading values:

```csharp
IConfiguration config = builder.Configuration;
string? host = config["Email:SmtpHost"];                 // ":" separates levels
int port = config.GetValue<int>("Email:Port");
string? cs = config.GetConnectionString("Orders");
```

**Environment variables** use `__` (double underscore) for levels: `Email__SmtpHost=smtp.test.local`. This is how you configure containers and cloud deployments.

**Environment** is set by `DOTNET_ENVIRONMENT` (or `ASPNETCORE_ENVIRONMENT` for web apps): `Development`, `Staging`, `Production`. Visual Studio sets it in `Properties/launchSettings.json`.

### Secrets

**Never put secrets in `appsettings.json` or source control.**

- **Development:** User Secrets. Right-click the project > **Manage User Secrets**, or:
  ```powershell
  dotnet user-secrets init
  dotnet user-secrets set "Email:Password" "s3cr3t"
  ```
  Stored in your user profile, outside the repo.
- **Production:** environment variables injected by the platform, or a vault (**Azure Key Vault**, AWS Secrets Manager, HashiCorp Vault) added as a configuration source. Better still, use **managed identities** so there's no password at all.

---

## 4. The Options pattern

Instead of reading raw strings everywhere, bind configuration sections to strongly typed classes:

```csharp
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    [Required] public required string SmtpHost { get; init; }
    [Range(1, 65535)] public int Port { get; init; } = 587;
    [Required, EmailAddress] public required string From { get; init; }
}

builder.Services.AddOptions<EmailOptions>()
    .BindConfiguration(EmailOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();      // fail fast at startup, not at 3 AM on first use
```

`ValidateDataAnnotations` lives in the **Microsoft.Extensions.Options.DataAnnotations** package. ASP.NET Core apps already have it; in a worker or console app, add it yourself.

Consume it:

```csharp
public sealed class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    private readonly EmailOptions _options = options.Value;
    ...
}
```

| Interface | Lifetime | Reloads when config changes? | Use in |
|---|---|---|---|
| `IOptions<T>` | singleton | No | Most cases |
| `IOptionsSnapshot<T>` | scoped | Yes, per request | Scoped services needing fresh values |
| `IOptionsMonitor<T>` | singleton | Yes, with change callback | Singletons needing live values |

For AOT and speed, add the **options validation source generator**: mark a `partial class` with `[OptionsValidator]` implementing `IValidateOptions<EmailOptions>`.

---

## 5. Logging

Inject `ILogger<T>` where `T` is the class doing the logging (it becomes the log *category*).

```csharp
public sealed class OrderService(ILogger<OrderService> logger)
{
    public void Place(Order order)
    {
        logger.LogInformation("Placing order {OrderId} for {CustomerId} totaling {Total}",
            order.Id, order.CustomerId, order.Total);
    }
}
```

### Structured logging: the golden rule

Use **message templates with named placeholders**, never string interpolation:

```csharp
logger.LogInformation("Order {OrderId} shipped", orderId);    // GOOD: OrderId becomes a searchable field
logger.LogInformation($"Order {orderId} shipped");             // BAD: just a string; also allocates even when disabled
```

Structured logs let you query "all logs where OrderId = 123" in Seq, Elastic, Azure Monitor, Datadog, etc.

### Levels

`Trace` < `Debug` < `Information` < `Warning` < `Error` < `Critical`. Configure the minimum per category:

```json
"Logging": {
  "LogLevel": {
    "Default": "Information",
    "Microsoft.AspNetCore": "Warning",
    "Microsoft.EntityFrameworkCore.Database.Command": "Information",
    "Contoso": "Debug"
  }
}
```

### High-performance logging with source generation

```csharp
public static partial class Log
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Placing order {OrderId} for {CustomerId}")]
    public static partial void PlacingOrder(this ILogger logger, Guid orderId, string customerId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Payment failed for order {OrderId}")]
    public static partial void PaymentFailed(this ILogger logger, Guid orderId, Exception ex);
}

logger.PlacingOrder(order.Id, order.CustomerId);
```

Zero allocations when the level is disabled, and compile-time checked templates. Use this for hot paths and as a team convention.

### Scopes

Attach context to every log within a block:

```csharp
using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
{
    logger.LogInformation("Processing");   // includes CorrelationId
}
```

### Providers

The built-in providers write to the console, debug, and EventSource. In production you'll send logs through **OpenTelemetry** (Lesson 21) or use **Serilog** (very popular) with sinks for Seq, Elasticsearch, files, and more.

---

## 6. Hosted services and app lifetime

`IHostedService` / `BackgroundService` run alongside your app (Lesson 20 goes deep). `IHostApplicationLifetime` lets you hook start/stop events. On shutdown, the host signals `stoppingToken` and waits (default 30 seconds, configurable via `HostOptions.ShutdownTimeout`) for services to finish.

> **Coming from Java/Spring:** The Generic Host ≈ Spring Boot's application context. `AddScoped` ≈ request scope, `AddSingleton` ≈ singleton bean. Options pattern ≈ `@ConfigurationProperties`. `ILogger<T>` ≈ SLF4J.
>
> **Coming from Node:** there's no direct equivalent in Express; think of NestJS's DI and `@nestjs/config`.
>
> **Coming from Python:** Similar to FastAPI's `Depends` plus pydantic-settings, but with explicit lifetimes.

---

## Exercises

> **Worked solutions:** [solutions/12-host](solutions/12-host/README.md). Try each exercise yourself before you look.

1. **Worker app:** Create a worker that every 10 seconds reads a folder path from `IOptionsMonitor<FolderWatchOptions>`, counts files, and logs the count with structured logging. Change `appsettings.json` while it runs and confirm it picks up the new path.
2. **Lifetimes experiment:** Register a class that has a `Guid Id` property set in its constructor as singleton, scoped, and transient (three separate types). Create two scopes and resolve each type twice per scope. Print the IDs and explain the output.
3. **Captive dependency:** Register a singleton that depends on a scoped service. Run with `ValidateScopes = true` and read the error. Fix it with `IServiceScopeFactory`.
4. **Options validation:** Add `ValidateOnStart` to `EmailOptions`, remove the `From` setting, and see the startup failure. Then set it via an environment variable (`Email__From`) and via user secrets.
5. **LoggerMessage:** Convert all logging in your worker to `[LoggerMessage]` source-generated methods. Find the generated code in Solution Explorer.
6. **Test DI:** Write a unit test that builds a `ServiceCollection`, calls your `AddInfrastructure` extension, builds the provider with `ValidateOnBuild = true`, and resolves every registered service. This catches broken registrations in CI.

## Check yourself

1. What does `Host.CreateApplicationBuilder` configure for you?
2. Explain singleton, scoped, and transient. Which lifetime should a `DbContext` have, and why?
3. What is a captive dependency and how do you detect it?
4. In what order are configuration sources applied? How do you set `Email:SmtpHost` via an environment variable?
5. Why is `LogInformation($"Order {id}")` worse than `LogInformation("Order {Id}", id)`?

## Further reading

- .NET Generic Host: https://learn.microsoft.com/dotnet/core/extensions/generic-host
- Dependency injection: https://learn.microsoft.com/dotnet/core/extensions/dependency-injection
- Configuration: https://learn.microsoft.com/dotnet/core/extensions/configuration
- Options pattern: https://learn.microsoft.com/dotnet/core/extensions/options
- Logging and compile-time logging source generation: https://learn.microsoft.com/dotnet/core/extensions/logger-message-generator
