using Contoso.Ordering.Api;

namespace Contoso.Ordering.Host;

// An explicit Main (instead of top-level statements) because the referenced Lesson 22 API
// already has a public "Program" class, and two would clash.
public static class OrderingHost
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.AddServiceDefaults();   // OpenTelemetry, health checks, service discovery, resilience
        builder.AddOrderingApi();       // everything from Lesson 22

        // Aspire passes the database as ConnectionStrings__ordering; Lesson 22 reads "Ordering".
        if (builder.Configuration.GetConnectionString("ordering") is { } cs)
            builder.Configuration["ConnectionStrings:Ordering"] = cs;

        var app = builder.Build();
        app.MapDefaultEndpoints();      // /health (ready) and /alive (live)
        await app.UseOrderingApiAsync();

        await app.RunAsync();
    }
}
