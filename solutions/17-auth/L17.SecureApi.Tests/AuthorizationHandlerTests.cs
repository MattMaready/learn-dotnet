using System.Security.Claims;
using L17.SecureApi.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.Extensions.Time.Testing;

namespace L17.SecureApi.Tests;

// Exercises 2 and 3: authorization handlers are plain classes. Unit test them by building
// a ClaimsPrincipal and an AuthorizationHandlerContext.
public class OrderAuthorizationHandlerTests
{
    private static ClaimsPrincipal User(string id, params string[] roles) =>
        new(new ClaimsIdentity(
            [new Claim("sub", id), .. roles.Select(r => new Claim("roles", r))],
            authenticationType: "test", nameType: "sub", roleType: "roles"));

    private static async Task<bool> Can(ClaimsPrincipal user, OperationAuthorizationRequirement op, Order order)
    {
        var context = new AuthorizationHandlerContext([op], user, order);
        await new OrderAuthorizationHandler().HandleAsync(context);
        return context.HasSucceeded;
    }

    private static readonly Order AlicesPending = new(Guid.NewGuid(), "alice", OrderStatus.Pending);
    private static readonly Order AlicesShipped = new(Guid.NewGuid(), "alice", OrderStatus.Shipped);

    [Fact] public async Task Owner_CanRead() => (await Can(User("alice"), OrderOperations.Read, AlicesPending)).ShouldBeTrue();
    [Fact] public async Task Stranger_CannotRead() => (await Can(User("bob"), OrderOperations.Read, AlicesPending)).ShouldBeFalse();
    [Fact] public async Task Owner_CanCancelPending() => (await Can(User("alice"), OrderOperations.Cancel, AlicesPending)).ShouldBeTrue();
    [Fact] public async Task Owner_CannotCancelShipped() => (await Can(User("alice"), OrderOperations.Cancel, AlicesShipped)).ShouldBeFalse();
    [Fact] public async Task Stranger_CannotCancel() => (await Can(User("bob"), OrderOperations.Cancel, AlicesPending)).ShouldBeFalse();
    [Fact] public async Task Admin_CanDoAnything() => (await Can(User("root", "Admin"), OrderOperations.Cancel, AlicesShipped)).ShouldBeTrue();

    [Fact]
    public async Task Anonymous_CannotRead() =>
        (await Can(new ClaimsPrincipal(new ClaimsIdentity()), OrderOperations.Read, AlicesPending)).ShouldBeFalse();
}

public class WorkingHoursHandlerTests
{
    private static async Task<bool> AllowedAt(int hour, int minute)
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 3, 2, hour, minute, 0, TimeSpan.Zero));
        var requirement = new WorkingHoursRequirement(new(8, 0), new(18, 0));
        var context = new AuthorizationHandlerContext([requirement], new ClaimsPrincipal(), null);
        await new WorkingHoursHandler(time).HandleAsync(context);
        return context.HasSucceeded;
    }

    [Theory]
    [InlineData(7, 59, false)]
    [InlineData(8, 0, true)]
    [InlineData(17, 59, true)]
    [InlineData(18, 0, false)]
    public async Task Boundaries(int hour, int minute, bool expected) =>
        (await AllowedAt(hour, minute)).ShouldBe(expected);
}
