# Lesson 17 solutions

Run with `dotnet run --project L17.SecureApi` (http://localhost:5017), then use [todos.http](L17.SecureApi/todos.http). In Development, `/dev/token?user=alice&roles=Admin` issues a signed test token.

| Exercise | Where |
|---|---|
| 1. Secure the Todo API: authentication by default, users see only their own todos | Fallback policy in [Program.cs](L17.SecureApi/Program.cs); per-user filtering in [Todos.cs](L17.SecureApi/Todos.cs) |
| 2. Admin policy and a working-hours requirement | `Policies.Admin` and `WorkingHoursHandler` in [Policies.cs](L17.SecureApi/Auth/Policies.cs); unit tests in [AuthorizationHandlerTests.cs](L17.SecureApi.Tests/AuthorizationHandlerTests.cs) |
| 3. Resource-based `OrderAuthorizationHandler` | [Policies.cs](L17.SecureApi/Auth/Policies.cs), with every branch unit tested |
| 4. A real identity provider | See below |
| 5. Identity with passkeys | See below |

[SecureApiTests.cs](L17.SecureApi.Tests/SecureApiTests.cs) calls the API with real signed JWTs and checks 401 (no token or a tampered one), 403 (wrong role, outside working hours), and that another user's todo returns 404 rather than revealing it exists.

## About the dev tokens

[DevTokens.cs](L17.SecureApi/Auth/DevTokens.cs) signs tokens with a random key generated at startup, which stands in for an identity provider. The built-in tool does the same thing:

```powershell
cd L17.SecureApi
dotnet user-jwts create --name alice --role Admin
```

`user-jwts` stores its signing key in your user secrets and configures the `Bearer` scheme in `appsettings.Development.json`. If you switch to it, remove the `Configure<DevTokenOptions>` block from `Program.cs`.

## Exercise 4: a real identity provider (Keycloak in Docker)

```powershell
docker run -p 8080:8080 -e KC_BOOTSTRAP_ADMIN_USERNAME=admin -e KC_BOOTSTRAP_ADMIN_PASSWORD=admin quay.io/keycloak/keycloak:26.0 start-dev
```

1. In the Keycloak admin console (http://localhost:8080), create a realm `contoso`, a client `todos-api` with **Client authentication** on and **Service accounts** enabled.
2. Replace the dev-key configuration in `Program.cs` with:
   ```csharp
   builder.Services.AddAuthentication().AddJwtBearer(o =>
   {
       o.Authority = "http://localhost:8080/realms/contoso";
       o.Audience = "account";            // or a dedicated audience you configure in Keycloak
       o.RequireHttpsMetadata = false;    // local development only
       o.MapInboundClaims = false;
   });
   ```
3. Get a token with the client credentials flow and call the API:
   ```powershell
   $t = (Invoke-RestMethod -Method Post http://localhost:8080/realms/contoso/protocol/openid-connect/token `
         -Body @{ grant_type="client_credentials"; client_id="todos-api"; client_secret="<secret>" }).access_token
   Invoke-RestMethod http://localhost:5017/todos -Headers @{ Authorization = "Bearer $t" }
   ```

## Exercise 5: Identity with passkeys

In Visual Studio 2026: **New Project > Blazor Web App**, Authentication type **Individual Accounts**. Or from the CLI:

```powershell
dotnet new blazor -n PasskeyDemo --auth Individual
```

Run it, register, then add a passkey under **Manage account**. The interesting code is in `Components/Account` and the `AddIdentityCore` call in `Program.cs`.
