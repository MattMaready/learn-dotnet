using System.Security.Claims;
using Contoso.Ordering.Application;
using Contoso.Ordering.Domain;
using Contoso.SharedKernel;

namespace Contoso.Ordering.Api.Common;

// One place that turns domain errors into HTTP responses (ProblemDetails).
// The error code's convention decides the status: *.not_found -> 404, *.conflict.* -> 409, *.validation.* -> 400.
public static class ResultHttpExtensions
{
    public static IResult ToProblem(this Error error)
    {
        int status = error.Code switch
        {
            var c when c.EndsWith(".not_found", StringComparison.Ordinal) => StatusCodes.Status404NotFound,
            var c when c.Contains(".conflict.", StringComparison.Ordinal) => StatusCodes.Status409Conflict,
            var c when c.Contains(".validation.", StringComparison.Ordinal) => StatusCodes.Status400BadRequest,
            _ => StatusCodes.Status422UnprocessableEntity,
        };
        return TypedResults.Problem(error.Message, statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = error.Code });
    }
}

// The customer is whoever the token says (the "sub" claim). Never taken from the request body.
public sealed class HttpCurrentCustomer(IHttpContextAccessor accessor) : ICurrentCustomer
{
    public CustomerId Id =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirstValue("sub"), out var id)
            ? new CustomerId(id)
            : throw new InvalidOperationException("No authenticated customer");
}

public static class UserExtensions
{
    public static string DisplayName(this ClaimsPrincipal user) => user.FindFirstValue("name") ?? user.FindFirstValue("sub") ?? "unknown";
}
