using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace L17.SecureApi.Auth;

// Development-only token issuer, standing in for a real identity provider.
// `dotnet user-jwts create` does the same job (see README). In production, tokens come from
// Entra ID, Okta, Keycloak, etc., and this API only VALIDATES them; it never issues them.
public sealed class DevTokenOptions
{
    public const string SectionName = "DevTokens";

    public string Issuer { get; set; } = "https://dev-issuer.local";
    public string Audience { get; set; } = "api://contoso-todos";

    // A random 256-bit key generated at startup unless configured. Never commit a real key.
    public string SigningKey { get; set; } = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    public SymmetricSecurityKey Key => new(Convert.FromBase64String(SigningKey));
}

public static class DevTokens
{
    public static string Create(DevTokenOptions options, string userId, IEnumerable<string>? roles = null,
        IDictionary<string, string>? extraClaims = null, TimeSpan? lifetime = null)
    {
        var claims = new List<Claim> { new("sub", userId), new("name", userId) };
        claims.AddRange((roles ?? []).Select(r => new Claim("roles", r)));
        claims.AddRange((extraClaims ?? new Dictionary<string, string>()).Select(kv => new Claim(kv.Key, kv.Value)));

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.Add(lifetime ?? TimeSpan.FromHours(1)),
            SigningCredentials = new SigningCredentials(options.Key, SecurityAlgorithms.HmacSha256),
        });
    }
}
