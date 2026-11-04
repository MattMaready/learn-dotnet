using Microsoft.AspNetCore.Diagnostics;

namespace L14.CatalogApi.Errors;

// Exercise 2: map known exceptions to status codes in one place.
// Anything else falls through to the default handler: a generic 500 with no details in Production.
public sealed class DomainExceptionHandler(IProblemDetailsService problems, ILogger<DomainExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
            ConflictException => (StatusCodes.Status409Conflict, "Conflict"),
            DomainException => (StatusCodes.Status422UnprocessableEntity, "Business rule violated"),
            _ => (0, null)
        };

        if (status == 0) return false;

        logger.LogWarning(exception, "Handled {ExceptionType}", exception.GetType().Name);
        http.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = exception,
            ProblemDetails = { Title = title, Detail = exception.Message, Status = status },
        });
    }
}
