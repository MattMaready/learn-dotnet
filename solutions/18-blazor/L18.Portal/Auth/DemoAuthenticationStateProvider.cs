using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace L18.Portal.Auth;

// DEMO ONLY: lets you switch between an "admin" and a "viewer" with a button, so you can see
// <AuthorizeView> and the service-side check in action without setting up a real identity provider.
// In a real app, authentication comes from OIDC or Identity (Lesson 17) and you'd delete this class.
public sealed class DemoAuthenticationStateProvider : AuthenticationStateProvider
{
    private ClaimsPrincipal _user = Viewer();

    public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
        Task.FromResult(new AuthenticationState(_user));

    public void SignInAs(bool admin)
    {
        _user = admin ? Admin() : Viewer();
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
    }

    private static ClaimsPrincipal Viewer() => Create("viewer");
    private static ClaimsPrincipal Admin() => Create("admin", "OrderAdmin");

    private static ClaimsPrincipal Create(string name, params string[] roles) =>
        new(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, name), .. roles.Select(r => new Claim(ClaimTypes.Role, r))],
            authenticationType: "demo"));
}
