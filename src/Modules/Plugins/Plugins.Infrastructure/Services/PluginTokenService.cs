using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Plugins.Application.Abstractions;

namespace Plugins.Infrastructure.Services;

/// <summary>
/// Generates short-lived, signed JWTs scoped to a plugin installation context.
///
/// <para>
/// Reads the shared <c>Jwt</c> configuration section from <c>appsettings.json</c>
/// so that tokens are signed with the same HMAC-SHA256 key used by the Identity module.
/// This ensures the global JWT middleware can validate plugin tokens without any additional
/// configuration.
/// </para>
///
/// <para>
/// <b>Token Claims:</b>
/// <list type="bullet">
///   <item><c>sub</c> — plugin installation ID (unique per-tenant install)</item>
///   <item><c>tenant_id</c> / <c>tenantId</c> — owning tenant (dual claim for compatibility)</item>
///   <item><c>scope</c> — "plugin-api" (restricts to plugin endpoints)</item>
///   <item><c>plugin_id</c> — plugin definition ID for audit</item>
///   <item><c>user</c> — "false" (plugin tokens are non-user)</item>
///   <item><c>plugin_token</c> — "true" (identifies this as a plugin-scoped token)</item>
///   <item><c>plugin_permission</c> — per-permission claims (optional)</item>
/// </list>
/// </para>
///
/// <para>
/// <b>Security:</b> Tokens expire in 1 hour. Plugins must re-exchange their API key
/// for a new token before expiry. No refresh token mechanism — API keys serve that purpose.
/// </para>
/// </summary>
public sealed class PluginTokenService : IPluginTokenService
{
    private readonly SymmetricSecurityKey _signingKey;
    private readonly string _issuer;
    private readonly string _audience;

    /// <summary>
    /// Initializes the service by reading JWT configuration from the <c>Jwt</c> section.
    /// </summary>
    /// <param name="configuration">Application configuration (appsettings.json).</param>
    /// <exception cref="InvalidOperationException">
    /// Thrown if <c>Jwt:Secret</c> is missing or shorter than 32 characters.
    /// </exception>
    public PluginTokenService(IConfiguration configuration)
    {
        var secret = configuration["Jwt:Secret"]
            ?? throw new InvalidOperationException(
                "Jwt:Secret is not configured in appsettings.json."
            );

        if (secret.Length < 32)
            throw new InvalidOperationException(
                "Jwt:Secret must be at least 32 characters for HMAC-SHA256 signing."
            );

        _signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        _issuer = configuration["Jwt:Issuer"] ?? "SCRIPE";
        _audience = configuration["Jwt:Audience"] ?? "SCRIPE";
    }

    /// <inheritdoc />
    /// <remarks>
    /// The generated token includes:
    /// <list type="bullet">
    ///   <item><c>sub</c> (NameIdentifier) — installation ID</item>
    ///   <item><c>tenantId</c> — for <c>ICurrentUser.TenantId</c> resolution</item>
    ///   <item><c>tenant_id</c> — snake_case alias for plugin SDK compatibility</item>
    ///   <item><c>scope</c> — "plugin-api"</item>
    ///   <item><c>plugin_id</c> — definition ID for audit trail</item>
    ///   <item><c>user</c> — "false" (plugin tokens never have user privileges)</item>
    ///   <item><c>plugin_token</c> — "true" (allows middleware to identify plugin tokens)</item>
    ///   <item><c>plugin_permission</c> — one claim per granted permission</item>
    /// </list>
    /// Expiry: 1 hour from generation. Algorithm: HMAC-SHA256.
    /// </remarks>
    public string GeneratePluginToken(
        Guid installationId,
        Guid tenantId,
        Guid pluginDefinitionId,
        IEnumerable<string>? permissions = null
    )
    {
        var issuedAt = DateTimeOffset.UtcNow;
        var jti = Guid.NewGuid().ToString();

        var claims = new List<Claim>
        {
            // Standard JWT identifiers — enables IAccountRevocationCache JTI and IAT revocation checks
            new(JwtRegisteredClaimNames.Jti, jti),
            new(
                JwtRegisteredClaimNames.Iat,
                issuedAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
                ClaimValueTypes.Integer64
            ),
            new(
                "scripe_iat_ms",
                issuedAt.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture)
            ),
            // Standard JWT subject — identifies the plugin installation
            new(ClaimTypes.NameIdentifier, installationId.ToString()),
            // Non-user marker — prevents plugin tokens from passing [OperationalUserOnly] checks
            new("operational_user", "false"),
            // Plugin token marker — allows middleware/policies to distinguish plugin tokens
            new("plugin_token", "true"),
            // Tenant claims — dual format for ICurrentUser compatibility + SDK convenience
            new("tenantId", tenantId.ToString()),
            new("tenant_id", tenantId.ToString()),
            // Plugin metadata
            new("scope", "plugin-api"),
            new("plugin_id", pluginDefinitionId.ToString()),
            new("installation_id", installationId.ToString()),
        };

        // Add per-permission claims for fine-grained plugin authorization
        if (permissions is not null)
        {
            foreach (var permission in permissions)
            {
                if (!string.IsNullOrWhiteSpace(permission))
                {
                    claims.Add(new Claim("plugin_permission", permission));
                }
            }
        }

        var credentials = new SigningCredentials(_signingKey, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _issuer,
            audience: _audience,
            claims: claims,
            notBefore: issuedAt.UtcDateTime,
            expires: issuedAt.UtcDateTime.AddHours(1),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
