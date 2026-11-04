using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace L17.SecureApi.Auth;

public static class Policies
{
    public const string Admin = "Admin";
    public const string WorkingHoursOnly = "WorkingHoursOnly";
}

public interface ICurrentUser
{
    string? Id { get; }
    bool IsInRole(string role);
}

// Wraps HttpContext.User so services don't depend on HttpContext.
public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;
    public string? Id => User?.FindFirst("sub")?.Value;
    public bool IsInRole(string role) => User?.IsInRole(role) ?? false;
}

// Exercise 2: a custom requirement. Deletes are only allowed 08:00-18:00 (UTC here, for simplicity).
public sealed record WorkingHoursRequirement(TimeOnly Start, TimeOnly End) : IAuthorizationRequirement;

public sealed class WorkingHoursHandler(TimeProvider time) : AuthorizationHandler<WorkingHoursRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, WorkingHoursRequirement requirement)
    {
        var now = TimeOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        if (now >= requirement.Start && now < requirement.End) context.Succeed(requirement);
        return Task.CompletedTask;   // not calling Succeed means "not satisfied"
    }
}

// Exercise 3: resource-based authorization for orders.
public enum OrderStatus { Pending, Shipped }

public sealed record Order(Guid Id, string CustomerUserId, OrderStatus Status);

public static class OrderOperations
{
    public static readonly OperationAuthorizationRequirement Read = new() { Name = nameof(Read) };
    public static readonly OperationAuthorizationRequirement Cancel = new() { Name = nameof(Cancel) };
}

public sealed class OrderAuthorizationHandler : AuthorizationHandler<OperationAuthorizationRequirement, Order>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context,
        OperationAuthorizationRequirement operation, Order order)
    {
        var userId = context.User.FindFirst("sub")?.Value;
        bool isOwner = userId is not null && order.CustomerUserId == userId;

        if (context.User.IsInRole("Admin"))
            context.Succeed(operation);
        else if (operation.Name == OrderOperations.Read.Name && isOwner)
            context.Succeed(operation);
        else if (operation.Name == OrderOperations.Cancel.Name && isOwner && order.Status == OrderStatus.Pending)
            context.Succeed(operation);

        return Task.CompletedTask;
    }
}
