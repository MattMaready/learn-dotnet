namespace L16.Advanced.Data;

// Exercise 3: the tenant and user come from request headers here, to keep the demo simple.
// In a real app they come from the authenticated user's claims (Lesson 17). Never trust a
// tenant header from an anonymous caller in production.
public sealed class HeaderTenantContext(IHttpContextAccessor accessor) : ITenantContext
{
    public const string Header = "X-Tenant-Id";

    public string TenantId =>
        accessor.HttpContext?.Request.Headers[Header].FirstOrDefault() is { Length: > 0 } tenant
            ? tenant
            : throw new InvalidOperationException($"The {Header} header is required");
}

public sealed class HeaderCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public string? Id => accessor.HttpContext?.Request.Headers["X-User-Id"].FirstOrDefault() ?? "anonymous";
}
