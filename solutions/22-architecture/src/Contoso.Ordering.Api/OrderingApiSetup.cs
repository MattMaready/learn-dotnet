using Contoso.Ordering.Api.Common;
using Contoso.Ordering.Api.Features.Orders;
using Contoso.Ordering.Application;
using Contoso.Ordering.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

namespace Contoso.Ordering.Api;

// All of the API's setup in two methods, so other hosts can reuse it.
// (Lesson 25's Aspire host calls these and adds the Aspire service defaults on top.)
public static class OrderingApiSetup
{
    public static WebApplicationBuilder AddOrderingApi(this WebApplicationBuilder builder)
    {
        builder.Services.AddOpenApi();
        builder.Services.AddProblemDetails();
        builder.Services.AddValidation();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton(TimeProvider.System);

        // --- Composition root: wire each layer ---
        builder.Services.AddOrderingInfrastructure(builder.Configuration);
        builder.Services.AddScoped<ICurrentCustomer, HttpCurrentCustomer>();
        builder.Services.AddScoped<PlaceOrderHandler>();
        builder.Services.AddScoped<CancelOrderHandler>();
        builder.Services.AddScoped<GetOrderHandler>();

        // --- Auth (dev tokens; see Common/DevAuth.cs) ---
        var devAuth = new DevAuth();
        builder.Services.AddSingleton(devAuth);
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o => DevAuth.Configure(o, devAuth));
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        return builder;
    }

    public static async Task UseOrderingApiAsync(this WebApplication app)
    {
        if (app.Configuration.GetValue("Database:CreateOnStartup", true))
        {
            // EnsureCreated keeps the sample simple. Real apps use migrations (Lesson 15).
            await using var scope = app.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<OrderingDbContext>().Database.EnsureCreatedAsync();
        }

        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapOpenApi().AllowAnonymous();

        var orders = app.MapGroup("/orders").WithTags("Orders");
        orders.MapCleanArchitectureEndpoints();   // exercise 1: use cases from the Application layer
        ShipOrder.Map(orders);                    // exercise 2: vertical slices
        AddOrderNote.Map(orders);
        ListCustomerOrders.Map(orders);
        OrderHistory.Map(orders);                 // exercise 5: Dapper read model

        if (app.Environment.IsDevelopment())
        {
            // DEVELOPMENT ONLY: GET /dev/token?customerId=<guid>&roles=Warehouse
            app.MapGet("/dev/token", (Guid? customerId, string? roles, DevAuth dev) =>
                    dev.CreateToken(customerId ?? Guid.NewGuid(), "dev-user", roles?.Split(',') ?? []))
                .AllowAnonymous();
        }
    }
}
