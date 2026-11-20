using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Identity.Application.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Issues and validates HMAC-SHA256 JWT access tokens and cryptographic refresh tokens.
/// </summary>
public sealed class JwtService : IJwtService
{
    private readonly JwtOptions _options;
    private readonly SymmetricSecurityKey _key;

    /// <summary>
    /// Initializes a new instance of the <see cref="JwtService"/> class.
    /// </summary>
    /// <param name="options">Bound JWT signing and lifetime configuration options.</param>
    public JwtService(IOptions<JwtOptions> options)
    {
        _options = options.Value;
        if (string.IsNullOrWhiteSpace(_options.Secret))
        {
            throw new InvalidOperationException(
                "Jwt:Secret must be configured and cannot be empty."
            );
        }
        _key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Secret));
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
        bool mustChangePassword = false,
        Guid? impersonatorAdminId = null
    )
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")), // Per-token unique ID for CSRF binding
            new(ClaimTypes.NameIdentifier, adminId.ToString()),
            new(ClaimTypes.Name, username),
            new("admin", "true"),
        };

        if (impersonatorAdminId.HasValue && impersonatorAdminId.Value != Guid.Empty)
        {
            claims.Add(new Claim("imp", impersonatorAdminId.Value.ToString("D")));
        }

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

    /// <summary>
    /// Generates a signed JWT access token for a standard end user.
    /// </summary>
    /// <param name="userId">Unique identifier of the user.</param>
    /// <param name="username">Authenticated username claim value.</param>
    /// <param name="tenantId">Optional tenant identifier claim.</param>
    /// <returns>A serialized JWT access token string.</returns>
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

    /// <summary>
    /// Generates a cryptographically secure random refresh token encoded as Base64.
    /// </summary>
    /// <returns>A 512-bit random Base64 refresh token string.</returns>
    public string GenerateRefreshToken()
    {
        var randomBytes = new byte[64];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomBytes);
        return Convert.ToBase64String(randomBytes);
    }

    /// <summary>
    /// Validates a JWT access token's signature, issuer, audience, and lifetime.
    /// </summary>
    /// <param name="token">Serialized JWT access token string.</param>
    /// <returns>Validation result containing validity flag, parsed user ID, and username when valid.</returns>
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
        var issuedAt = DateTimeOffset.UtcNow;

        // Keep standard NumericDate seconds for JWT interoperability and add signed millisecond
        // precision for the account-wide revocation cutoff.
        var allClaims = claims
            .Append(
                new Claim(
                    JwtRegisteredClaimNames.Iat,
                    issuedAt.ToUnixTimeSeconds().ToString(),
                    ClaimValueTypes.Integer64
                )
            )
            .Append(
                new Claim(
                    "scripe_iat_ms",
                    issuedAt.ToUnixTimeMilliseconds().ToString(),
                    ClaimValueTypes.Integer64
                )
            );

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: allClaims,
            expires: issuedAt.UtcDateTime.AddMinutes(_options.ExpiryMinutes),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
