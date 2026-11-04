namespace L13.TodoApi.Filters;

// Exercise 4: an endpoint filter that rejects requests without an X-Tenant-Id header.
public sealed class RequireTenantHeaderFilter : IEndpointFilter
{
    public const string Header = "X-Tenant-Id";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var tenant = context.HttpContext.Request.Headers[Header].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(tenant))
        {
            return TypedResults.Problem(
                detail: $"The {Header} header is required.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        context.HttpContext.Items["TenantId"] = tenant;
        return await next(context);
    }
}
