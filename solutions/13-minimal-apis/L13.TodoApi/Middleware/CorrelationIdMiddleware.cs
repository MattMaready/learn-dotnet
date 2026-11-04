namespace L13.TodoApi.Middleware;

// Exercise 2: reuse the caller's correlation ID (or create one), echo it in the response,
// and attach it to every log written during the request.
public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string Header = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context)
    {
        var id = context.Request.Headers[Header].FirstOrDefault() ?? Guid.NewGuid().ToString("n");
        context.Response.Headers[Header] = id;

        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = id }))
        {
            logger.LogDebug("Correlation middleware: before");
            await next(context);
            logger.LogDebug("Correlation middleware: after");
        }
    }
}
