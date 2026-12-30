using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Core.Application.Authorization;
using Identity.Application.Abstractions;
using Identity.Infrastructure.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Issues and validates HMAC-SHA256 JWT access tokens and cryptographic refresh tokens.
/// </summary>
public sealed class JwtService : IJwtService
{
    private readonly IHttpContextAccessor? _contextAccessor;
    private readonly JwtOptions _options;
    private readonly SymmetricSecurityKey _key;

    /// <summary>
    /// Initializes a new instance of the <see cref="JwtService"/> class.
    /// </summary>
    /// <param name="options">Bound JWT signing and lifetime configuration options.</param>
    /// <param name="contextAccessor">Optional request scope for authenticated relay issuance.</param>
    public JwtService(IOptions<JwtOptions> options, IHttpContextAccessor? contextAccessor = null)
    {
        _contextAccessor = contextAccessor;
        _options = options.Value;
        if (string.IsNullOrWhiteSpace(_options.Secret))
        {
            throw new InvalidOperationException(
                "Jwt:Secret must be configured and cannot be empty."
            );
        }
        _key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Secret));
    }

    /// <inheritdoc />
    public int ExpiryMinutes => ResolveExpiryMinutes(null);

    /// <inheritdoc />
    public int RefreshExpiryDays => _options.RefreshExpiryDays > 0 ? _options.RefreshExpiryDays : 7;

    /// <inheritdoc />
    public DateTime GetAccessTokenExpiresAtUtc(
        DateTimeOffset? issuedAtUtc = null,
        int? expiryMinutesOverride = null
    )
    {
        var issuedAt = (issuedAtUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();
        return issuedAt.UtcDateTime.AddMinutes(ResolveExpiryMinutes(expiryMinutesOverride));
    }

    /// <summary>
    /// Generate a lean operational user token with only identity + scoping claims.
    /// Authorization data (permissions, roles, FLS, scopes) lives in the server-side cache.
    /// Token size: ~300-400 bytes (vs ~4000+ bytes before).
    /// </summary>
    public string GenerateUserToken(
        Guid userId,
        string username,
        Guid? tenantId,
        string? hierarchyPath = null,
        bool mustChangePassword = false,
        Guid? impersonatorUserId = null,
        bool requireMfaEnrollment = false,
        DateTimeOffset? issuedAtUtc = null,
        int? expiryMinutesOverride = null
    )
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")), // Per-token unique ID for CSRF binding
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(ClaimTypes.Name, username),
            new(AccountPrincipalTypes.ClaimName, AccountPrincipalTypes.User),
            new("operational_user", "true"),
        };

        if (impersonatorUserId.HasValue && impersonatorUserId.Value != Guid.Empty)
        {
            claims.Add(new Claim("imp", impersonatorUserId.Value.ToString("D")));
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

        // Mandatory 2FA enrollment wall claim — enforced after MustChangePassword
        if (requireMfaEnrollment)
        {
            claims.Add(new Claim("mfa_enroll", "true"));
        }

        // NOTE: Roles, permissions, restricted_fields, and permission_scopes
        // are NO LONGER in the JWT token. They are resolved from the
        // IUserPermissionCache on each request. This keeps the token lean
        // and allows instant permission changes without re-login.

        return GenerateToken(claims, issuedAtUtc, expiryMinutesOverride);
    }

    /// <summary>
    /// Generates a signed JWT access token for a customer account.
    /// </summary>
    /// <param name="customerAccountId">Unique identifier of the customer account.</param>
    /// <param name="username">Authenticated username claim value.</param>
    /// <param name="tenantId">Optional tenant identifier claim.</param>
    /// <param name="mustChangePassword">Whether customer account requests are restricted until password change.</param>
    /// <param name="requireMfaEnrollment">Whether customer account requests are restricted until 2FA enrollment completes.</param>
    /// <param name="issuedAtUtc">Optional explicit UTC issuance timestamp for deterministic cutoff ordering.</param>
    /// <param name="expiryMinutesOverride">Optional access token TTL override in minutes.</param>
    /// <returns>A serialized JWT access token string.</returns>
    public string GenerateCustomerAccountToken(
        Guid customerAccountId,
        string username,
        Guid? tenantId = null,
        bool mustChangePassword = false,
        bool requireMfaEnrollment = false,
        DateTimeOffset? issuedAtUtc = null,
        int? expiryMinutesOverride = null
    )
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")), // Per-token unique ID for CSRF binding
            new(ClaimTypes.NameIdentifier, customerAccountId.ToString()),
            new(ClaimTypes.Name, username),
            new(AccountPrincipalTypes.ClaimName, AccountPrincipalTypes.CustomerAccount),
            new("operational_user", "false"),
        };

        if (tenantId.HasValue)
        {
            claims.Add(new Claim("tenantId", tenantId.Value.ToString()));
        }

        if (mustChangePassword)
        {
            claims.Add(new Claim("mcp", "true"));
        }

        if (requireMfaEnrollment)
        {
            claims.Add(new Claim("mfa_enroll", "true"));
        }

        return GenerateToken(claims, issuedAtUtc, expiryMinutesOverride);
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
    public (bool isValid, Guid? userId, string? username) ValidateToken(string token) =>
        ValidateAccountToken(token, out _);

    /// <inheritdoc />
    public string? GetRelayResponsePrincipalType(string token)
    {
        var delivery = _contextAccessor?.HttpContext?.Features.Get<SessionRelayDelivery>();
        if (delivery?.Match(token) is { } issuedFamily)
            return issuedFamily;

        ValidateAccountToken(token, out var family);
        return family;
    }

    private (bool isValid, Guid? userId, string? username) ValidateAccountToken(
        string token,
        out string? family
    )
    {
        family = null;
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

            if (
                AccountPrincipalClaims.TryRead(principal, out var isOperationalUser)
                && Guid.TryParse(userIdClaim, out var userId)
                && userId != Guid.Empty
            )
            {
                family = isOperationalUser
                    ? AccountPrincipalTypes.User
                    : AccountPrincipalTypes.CustomerAccount;
                return (true, userId, username);
            }

            return (false, null, null);
        }
        catch
        {
            return (false, null, null);
        }
    }

    private int ResolveExpiryMinutes(int? expiryMinutesOverride) =>
        expiryMinutesOverride is > 0
            ? expiryMinutesOverride.Value
            : (_options.ExpiryMinutes > 0 ? _options.ExpiryMinutes : 30);

    private string GenerateToken(
        IEnumerable<Claim> claims,
        DateTimeOffset? issuedAtUtc = null,
        int? expiryMinutesOverride = null
    )
    {
        var credentials = new SigningCredentials(_key, SecurityAlgorithms.HmacSha256);
        var issuedAt = (issuedAtUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();
        var expiryMinutes = ResolveExpiryMinutes(expiryMinutesOverride);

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
            expires: issuedAt.UtcDateTime.AddMinutes(expiryMinutes),
            signingCredentials: credentials
        );

        var encoded = new JwtSecurityTokenHandler().WriteToken(token);
        if (_contextAccessor?.HttpContext?.Features.Get<SessionRelayDelivery>() is { } delivery)
        {
            // Bind the decision before the issuer commits a rotation or password change.
            ValidateAccountToken(encoded, out var family);
            if (family is not null)
                delivery.Bind(encoded, family);
        }
        return encoded;
    }
}
