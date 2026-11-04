using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace L21.Observability;

// Stands in for a database connection, so the demo can "take it down" without Docker.
public sealed class FakeDatabase
{
    public bool IsUp { get; set; } = true;
}

public sealed class DatabaseHealthCheck(FakeDatabase db) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default) =>
        Task.FromResult(db.IsUp
            ? HealthCheckResult.Healthy("Database reachable")
            : HealthCheckResult.Unhealthy("Database unreachable"));
}
