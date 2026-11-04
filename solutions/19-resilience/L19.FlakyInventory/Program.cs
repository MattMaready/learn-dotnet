// Exercise 1: a deliberately unreliable "inventory" service.
// 30% of requests fail with 503 and 10% take 5 seconds. Tune with
// Chaos:FailureRate and Chaos:SlowRate (e.g. dotnet run -- --Chaos:FailureRate=0.5).
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var failureRate = app.Configuration.GetValue("Chaos:FailureRate", 0.3);
var slowRate = app.Configuration.GetValue("Chaos:SlowRate", 0.1);
long requests = 0;

app.MapGet("/api/stock/{sku}", async (string sku, ILogger<Program> logger, CancellationToken ct) =>
{
    var n = Interlocked.Increment(ref requests);
    var roll = Random.Shared.NextDouble();

    if (roll < failureRate)
    {
        logger.LogWarning("Request {N} for {Sku}: failing with 503", n, sku);
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }

    if (roll < failureRate + slowRate)
    {
        logger.LogWarning("Request {N} for {Sku}: being slow", n, sku);
        await Task.Delay(TimeSpan.FromSeconds(5), ct);
    }

    return Results.Ok(new { sku, available = Math.Abs(sku.GetHashCode()) % 100 });
});

app.Run();
