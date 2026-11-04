using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Contoso.Ordering.Api.Common;

// Development-only token issuing, as in Lesson 17. With a real identity provider, delete this
// and configure JwtBearer with Authority and Audience instead.
public sealed class DevAuth
{
    public const string Issuer = "https://dev-issuer.local";
    public const string Audience = "api://contoso-ordering";

    public SymmetricSecurityKey Key { get; } = new(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    public string CreateToken(Guid customerId, string name, params string[] roles)
    {
        var claims = new List<Claim> { new("sub", customerId.ToString()), new("name", name) };
        claims.AddRange(roles.Select(r => new Claim("roles", r)));
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddHours(8),
            SigningCredentials = new SigningCredentials(Key, SecurityAlgorithms.HmacSha256),
        });
    }

    public static void Configure(JwtBearerOptions o, DevAuth dev)
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters.ValidIssuer = Issuer;
        o.TokenValidationParameters.ValidAudience = Audience;
        o.TokenValidationParameters.IssuerSigningKey = dev.Key;
        o.TokenValidationParameters.NameClaimType = "name";
        o.TokenValidationParameters.RoleClaimType = "roles";
    }
}
