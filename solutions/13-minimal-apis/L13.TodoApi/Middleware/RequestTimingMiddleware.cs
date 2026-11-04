using System.Diagnostics;

namespace L13.TodoApi.Middleware;

// Exercise 2: request timing.
// Placed AFTER UseExceptionHandler (as in Program.cs), an exception thrown by an endpoint passes
// through here first: the "finally" still logs, but the status is still 200 because the
// exception handler hasn't written the 500 yet. Move it BEFORE UseExceptionHandler and it logs
// the final 500 instead. Try both.
public sealed class RequestTimingMiddleware(RequestDelegate next, ILogger<RequestTimingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            await next(context);
        }
        finally
        {
            logger.LogInformation("{Method} {Path} -> {StatusCode} in {ElapsedMs:F1} ms",
                context.Request.Method, context.Request.Path, context.Response.StatusCode,
                Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }
}
