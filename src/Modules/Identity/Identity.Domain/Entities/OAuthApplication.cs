using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// OAuth application registered to authenticate against SCRIPE (OIDC Server mode).
/// Third-party apps register here to use SCRIPE as their identity provider.
/// Syncs to OpenIddict's application store via a domain mapper.
/// </summary>
public class OAuthApplication : AuditableEntity<Guid>, ITenantAwareEntity, IConcurrencyAwareEntity
{
    /// <summary>
    /// Human-readable application name, e.g. "Mobile App", "Partner Portal".
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string DisplayName { get; set; } = null!;

    /// <summary>
    /// Generated unique client_id for OAuth2 flows.
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string ClientId { get; set; } = null!;

    /// <summary>
    /// BCrypt hash of the client_secret.
    /// Null for public clients (mobile apps, SPAs using PKCE).
    /// </summary>
    [AuditRedacted]
    [MaxLength(500)]
    public string? ClientSecretHash { get; set; }

    /// <summary>
    /// OAuth2 client type: "confidential" (server-side apps) or "public" (SPAs, mobile).
    /// </summary>
    [Required]
    [MaxLength(30)]
    public string ClientType { get; set; } = "confidential";

    /// <summary>
    /// JSON array of allowed redirect URIs, e.g. ["https://app.example.com/callback"].
    /// </summary>
    [MaxLength(2000)]
    public string RedirectUrisJson { get; set; } = "[]";

    /// <summary>
    /// JSON array of allowed post-logout redirect URIs.
    /// </summary>
    [MaxLength(2000)]
    public string PostLogoutRedirectUrisJson { get; set; } = "[]";

    /// <summary>
    /// Allowed OAuth2 scopes, space-separated.
    /// Default: "openid profile email".
    /// </summary>
    [MaxLength(500)]
    public string AllowedScopes { get; set; } = "openid profile email roles";

    /// <summary>
    /// Allowed OAuth2 grant types, space-separated.
    /// Default: "authorization_code". Options: "authorization_code", "client_credentials", "refresh_token".
    /// </summary>
    [MaxLength(500)]
    public string AllowedGrantTypes { get; set; } = "authorization_code";

    /// <summary>
    /// Authentication protocol: "oidc" (handles OAuth2 and OpenID Connect) or "saml".
    /// Default: "oidc".
    /// </summary>
    [Required]
    [MaxLength(30)]
    public string Protocol { get; set; } = "oidc";

    /// <summary>
    /// Scope to specific tenant. Null means system-wide.
    /// When set, the application can only authenticate users from this tenant.
    /// </summary>
    public Guid? TenantId { get; set; }

    // ═══════ SAML Identity Provider Configuration ═══════

    /// <summary>
    /// The external SAML Service Provider's Entity ID / Client ID.
    /// </summary>
    [MaxLength(500)]
    public string? SamlSpEntityId { get; set; }

    /// <summary>
    /// The external SAML Service Provider's Assertion Consumer Service (ACS) URL to POST tokens to.
    /// </summary>
    [MaxLength(500)]
    public string? SamlAcsUrl { get; set; }

    /// <summary>
    /// Optional public X.509 certificate of the SAML Service Provider for validating signed requests.
    /// </summary>
    [AuditRedacted]
    public string? SamlSpCertificate { get; set; }

    // ═══════ OIDC/OAuth2 Specifics ═══════

    /// <summary>
    /// Whether to show a consent screen before issuing tokens to this application.
    /// </summary>
    public bool RequireConsent { get; set; } = true;

    /// <summary>
    /// Whether to require PKCE (Proof Key for Code Exchange) for authorization code flow.
    /// Strongly recommended for all clients.
    /// </summary>
    public bool RequirePkce { get; set; } = true;

    /// <summary>
    /// Application logo URL, shown on the consent screen.
    /// </summary>
    [MaxLength(500)]
    public string? LogoUri { get; set; }

    /// <summary>
    /// Application description, shown on the consent screen.
    /// </summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>
    /// Lifetime of access tokens issued to this application, in minutes. Default: 60.
    /// </summary>
    public int AccessTokenLifetimeMinutes { get; set; } = 60;

    /// <summary>
    /// Lifetime of refresh tokens issued to this application, in days. Default: 14.
    /// </summary>
    public int RefreshTokenLifetimeDays { get; set; } = 14;

    // Navigation
    /// <summary>Navigation property to the owning tenant, if tenant-scoped.</summary>
    public virtual Tenant? Tenant { get; set; }

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
