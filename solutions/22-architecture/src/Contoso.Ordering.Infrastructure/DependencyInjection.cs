using Contoso.Ordering.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Contoso.Ordering.Infrastructure;

public static class DependencyInjection
{
    // Database:Provider is "Sqlite" (default, no setup needed) or "Postgres" (used by the Lesson 23
    // Testcontainers tests and the Lesson 25 Aspire AppHost).
    public static IServiceCollection AddOrderingInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddSingleton<DomainEventsToOutboxInterceptor>();

        var provider = config["Database:Provider"] ?? "Sqlite";
        var connectionString = config.GetConnectionString("Ordering");

        services.AddDbContext<OrderingDbContext>((sp, o) =>
        {
            if (provider.Equals("Postgres", StringComparison.OrdinalIgnoreCase))
                o.UseNpgsql(connectionString ?? throw new InvalidOperationException("ConnectionStrings:Ordering is required for Postgres"));
            else
                o.UseSqlite(connectionString ?? "Data Source=ordering.db");

            o.AddInterceptors(sp.GetRequiredService<DomainEventsToOutboxInterceptor>());
        });

        services.AddScoped<IOrderRepository, EfOrderRepository>();
        services.AddScoped<IOrderHistoryQuery, DapperOrderHistoryQuery>();
        return services;
    }
}
