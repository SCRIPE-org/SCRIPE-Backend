using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Identity.Application.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Defines utility methods and parameters for the Jwt Options component within the identity, billing, or system layers.
/// </summary>
public class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Secret { get; set; } = "change-this-to-a-secure-secret-key-min-32-chars";
    public string Issuer { get; set; } = "SCRIPE"; // Overridden from appsettings Jwt:Issuer
    public string Audience { get; set; } = "SCRIPE"; // Overridden from appsettings Jwt:Audience
    public int ExpiryMinutes { get; set; } = 60;
    public int RefreshExpiryDays { get; set; } = 7;
}

/// <summary>
/// Defines utility methods and parameters for the Jwt Service component within the identity, billing, or system layers.
/// </summary>
public sealed class JwtService : IJwtService
{
    private readonly JwtOptions _options;
    private readonly SymmetricSecurityKey _key;

    public JwtService(IOptions<JwtOptions> options)
    {
        _options = options.Value;
        var secret = string.IsNullOrWhiteSpace(_options.Secret)
            ? "change-this-to-a-secure-secret-key-min-32-chars"
            : _options.Secret;
        _key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
    }

    /// <summary>
    /// Generate a lean admin token with only identity + scoping claims.
    /// Authorization data (permissions, roles, FLS, scopes) lives in the server-side cache.
    /// Token size: ~300-400 bytes (vs ~4000+ bytes before).
    /// </summary>
    public string GenerateAdminToken(
        Guid adminId,
        string username,
        Guid? tenantId,
        string? hierarchyPath = null,
        bool mustChangePassword = false
    )
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")), // Per-token unique ID for CSRF binding
            new(ClaimTypes.NameIdentifier, adminId.ToString()),
            new(ClaimTypes.Name, username),
            new("admin", "true"),
        };

        if (tenantId.HasValue)
        {
            claims.Add(new Claim("tenantId", tenantId.Value.ToString()));
        }

        if (!string.IsNullOrEmpty(hierarchyPath))
        {
            claims.Add(new Claim("hierarchy_path", hierarchyPath));
        }

        // Must-change-password claim — enforced by MustChangePasswordMiddleware
        if (mustChangePassword)
        {
            claims.Add(new Claim("mcp", "true"));
        }

        // NOTE: Roles, permissions, restricted_fields, and permission_scopes
        // are NO LONGER in the JWT token. They are resolved from the
        // IAdminPermissionCache on each request. This keeps the token lean
        // and allows instant permission changes without re-login.

        return GenerateToken(claims);
    }

    public string GenerateUserToken(Guid userId, string username, Guid? tenantId = null)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")), // Per-token unique ID for CSRF binding
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(ClaimTypes.Name, username),
            new("admin", "false"),
        };

        if (tenantId.HasValue)
        {
            claims.Add(new Claim("tenantId", tenantId.Value.ToString()));
        }

        return GenerateToken(claims);
    }

    public string GenerateRefreshToken()
    {
        var randomBytes = new byte[64];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomBytes);
        return Convert.ToBase64String(randomBytes);
    }

    public (bool isValid, Guid? userId, string? username) ValidateToken(string token)
    {
        try
        {
            var tokenHandler = new JwtSecurityTokenHandler();
            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = _options.Issuer,
                ValidAudience = _options.Audience,
                IssuerSigningKey = _key,
                ClockSkew = TimeSpan.Zero,
            };

            var principal = tokenHandler.ValidateToken(
                token,
                validationParameters,
                out var validatedToken
            );

            var userIdClaim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var username = principal.FindFirst(ClaimTypes.Name)?.Value;

            if (Guid.TryParse(userIdClaim, out var userId))
            {
                return (true, userId, username);
            }

            return (false, null, null);
        }
        catch
        {
            return (false, null, null);
        }
    }

    private string GenerateToken(IEnumerable<Claim> claims)
    {
        var credentials = new SigningCredentials(_key, SecurityAlgorithms.HmacSha256);

        // Explicit iat claim (rather than relying on the library's implicit default) so the
        // account-revocation check in Core.Infrastructure's JwtBearerEvents.OnTokenValidated has
        // an unambiguous "this token was issued at exactly this instant" value to compare a
        // revocation timestamp against.
        var allClaims = claims.Append(
            new Claim(
                JwtRegisteredClaimNames.Iat,
                DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(),
                ClaimValueTypes.Integer64
            )
        );

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: allClaims,
            expires: DateTime.UtcNow.AddMinutes(_options.ExpiryMinutes),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
