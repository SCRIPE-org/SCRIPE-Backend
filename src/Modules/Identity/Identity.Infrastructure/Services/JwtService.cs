using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Identity.Application.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Identity.Infrastructure.Services;

public class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Secret { get; set; } = "change-this-to-a-secure-secret-key-min-32-chars";
    public string Issuer { get; set; } = "TemplateCQRS";
    public string Audience { get; set; } = "TemplateCQRS";
    public int ExpiryMinutes { get; set; } = 60;
    public int RefreshExpiryDays { get; set; } = 7;
}

public sealed class JwtService : IJwtService
{
    private readonly JwtOptions _options;
    private readonly SymmetricSecurityKey _key;

    public JwtService(IOptions<JwtOptions> options)
    {
        _options = options.Value;
        _key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Secret));
    }

    public string GenerateAdminToken(
        Guid adminId,
        string username,
        IEnumerable<string> roles,
        IEnumerable<string> permissions,
        Guid? tenantId,
        string? hierarchyPath = null,
        Dictionary<string, List<string>>? restrictedFields = null,
        Dictionary<string, string>? permissionScopes = null
    )
    {
        var claims = new List<Claim>
        {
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

        // Add restricted fields for field-level security
        if (restrictedFields != null && restrictedFields.Count > 0)
        {
            var json = System.Text.Json.JsonSerializer.Serialize(restrictedFields);
            claims.Add(new Claim("restricted_fields", json));
        }

        // Add permission scopes for permission-level scoping
        if (permissionScopes != null && permissionScopes.Count > 0)
        {
            var json = System.Text.Json.JsonSerializer.Serialize(permissionScopes);
            claims.Add(new Claim("permission_scopes", json));
        }

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        foreach (var permission in permissions)
        {
            claims.Add(new Claim("permission", permission));
        }

        return GenerateToken(claims);
    }

    public string GenerateUserToken(Guid userId, string username)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(ClaimTypes.Name, username),
            new("admin", "false"),
        };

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

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_options.ExpiryMinutes),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
