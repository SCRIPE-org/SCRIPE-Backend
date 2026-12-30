using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// Tenant-scoped configuration for external identity providers (OIDC, OAuth2, SAML).
/// Each tenant can configure their own IdPs. Null TenantId means system-wide (built-in social providers).
/// Operational User and CustomerAccount authentication are completely isolated via EnabledForOperationalUsers/EnabledForCustomerAccounts flags.
/// </summary>
public class IdentityProvider : AuditableEntity<Guid>, ITenantAwareEntity, IConcurrencyAwareEntity
{
    /// <summary>
    /// Human-readable name, e.g. "Corporate Azure AD", "Partner Okta".
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = null!;

    /// <summary>
    /// URL-safe identifier used in API routes and provider matching, e.g. "azure-ad", "okta-prod".
    /// Must be unique within a tenant.
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string Slug { get; set; } = null!;

    /// <summary>
    /// Authentication protocol: "oidc", "oauth2", "saml" (future).
    /// </summary>
    [Required]
    [MaxLength(30)]
    public string Protocol { get; set; } = "oidc";

    /// <summary>
    /// The tenant this provider is configured for.
    /// Null means system-wide (e.g., built-in Google/Facebook/Apple/Microsoft).
    /// </summary>
    public Guid? TenantId { get; set; }

    // ═══════ OIDC Configuration ═══════

    /// <summary>
    /// OIDC Authority URL (issuer), e.g. "https://login.microsoftonline.com/{tenant-id}/v2.0".
    /// Used to discover the OIDC configuration document automatically.
    /// </summary>
    [MaxLength(500)]
    public string? Authority { get; set; }

    /// <summary>
    /// OAuth2 Authorization Endpoint (Required if pure OAuth2 and no Authority discovery).
    /// </summary>
    [MaxLength(500)]
    public string? AuthorizationEndpoint { get; set; }

    /// <summary>
    /// OAuth2 Token Endpoint (Required if pure OAuth2 and no Authority discovery).
    /// </summary>
    [MaxLength(500)]
    public string? TokenEndpoint { get; set; }

    /// <summary>
    /// OAuth2 User Information Endpoint (Optional, used if pure OAuth2 and no Authority discovery).
    /// </summary>
    [MaxLength(500)]
    public string? UserInformationEndpoint { get; set; }

    /// <summary>
    /// OAuth2 client_id registered with the external provider.
    /// </summary>
    [MaxLength(200)]
    public string? ClientId { get; set; }

    /// <summary>
    /// OAuth2 client_secret, AES encrypted at rest.
    /// NEVER returned to the frontend — only used server-side during token exchange.
    /// </summary>
    [AuditRedacted]
    [MaxLength(500)]
    public string? ClientSecretEncrypted { get; set; }

    /// <summary>
    /// OAuth2 scopes to request, space-separated.
    /// Default: "openid profile email".
    /// </summary>
    [MaxLength(1000)]
    public string? Scopes { get; set; } = "openid profile email";

    /// <summary>
    /// Override redirect URI if needed. Defaults to the system callback URL.
    /// </summary>
    [MaxLength(500)]
    public string? RedirectUri { get; set; }

    // ═══════ SAML Configuration ═══════

    /// <summary>
    /// The external SAML Identity Provider's Entity ID / Issuer URI.
    /// </summary>
    [MaxLength(500)]
    public string? SamlIdpEntityId { get; set; }

    /// <summary>
    /// The external SAML Identity Provider's Single Sign-On (SSO) URL.
    /// </summary>
    [MaxLength(500)]
    public string? SamlSsoUrl { get; set; }

    /// <summary>
    /// The external SAML Identity Provider's public X.509 certificate for validating signatures.
    /// </summary>
    [AuditRedacted]
    public string? SamlCertificate { get; set; }

    // ═══════ Claim Mapping ═══════

    /// <summary>
    /// JSON object mapping external claim names to SCRIPE expected names.
    /// Example: {"sub":"oid", "email":"preferred_username", "name":"display_name"}
    /// Null means use standard OIDC claim names.
    /// </summary>
    [MaxLength(4000)]
    public string? ClaimMappingJson { get; set; }

    // ═══════ User and Customer Account Targeting (Complete Isolation) ═══════

    /// <summary>
    /// Whether this provider appears on the User login page.
    /// </summary>
    public bool EnabledForOperationalUsers { get; set; }

    /// <summary>
    /// Whether this provider appears on the CustomerAccount login page.
    /// </summary>
    public bool EnabledForCustomerAccounts { get; set; }

    /// <summary>
    /// Hybrid IdP MFA trust. When true, a successful sign-in through this provider is accepted
    /// as satisfying multi-factor authentication, so SCRIPE does not prompt for its own TOTP/passkey.
    /// When false, SCRIPE only trusts MFA proven by the provider's <c>amr</c>/<c>acr</c> claims.
    /// </summary>
    public bool TrustIdpMfa { get; set; }

    // ═══════ Branding ═══════

    /// <summary>
    /// URL to the provider's icon/logo for the login page button.
    /// </summary>
    [MaxLength(500)]
    public string? IconUrl { get; set; }

    /// <summary>
    /// CSS color for the login button, e.g. "#0078d4" for Microsoft blue.
    /// </summary>
    [MaxLength(50)]
    public string? ButtonColor { get; set; }

    /// <summary>
    /// Custom label for the login button, e.g. "Sign in with Corporate SSO".
    /// If null, defaults to "Sign in with {Name}".
    /// </summary>
    [MaxLength(200)]
    public string? ButtonLabel { get; set; }

    /// <summary>
    /// Sort order on the login page. Lower values appear first.
    /// </summary>
    public int DisplayOrder { get; set; }

    // Navigation
    /// <summary>Navigation property to the owning tenant, or null for platform-wide providers.</summary>
    public virtual Tenant? Tenant { get; set; }

    /// <summary>External login links established through this identity provider.</summary>
    public virtual ICollection<ExternalLogin> ExternalLogins { get; set; } = [];

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
