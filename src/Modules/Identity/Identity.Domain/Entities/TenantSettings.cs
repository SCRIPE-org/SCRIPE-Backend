using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Identity.Domain.Enums;

namespace Identity.Domain.Entities;

/// <summary>
/// Tenant Settings - Configurable options for a tenant.
/// One-to-one relationship with Tenant.
/// </summary>
public class TenantSettings : AuditableEntity<Guid>, IConcurrencyAwareEntity
{
    /// <summary>
    /// The tenant these settings belong to
    /// </summary>
    public Guid TenantId { get; set; }

    // ===== VENUE OPERATIONAL ACCESS =====

    /// <summary>
    /// Governs Site/Facility/Resource access after normal tenant membership, entitlement and
    /// permission checks. Defaults to TenantWide to preserve legacy installations until an
    /// administrator explicitly adopts restricted operational scopes.
    /// </summary>
    public VenueOperatorScopeMode VenueOperatorScopeMode { get; set; } =
        VenueOperatorScopeMode.TenantWide;

    // ===== QUOTA SETTINGS =====

    /// <summary>
    /// Maximum admins allowed (-1 = unlimited)
    /// </summary>
    public int MaxAdmins { get; set; } = -1;

    /// <summary>
    /// Maximum roles allowed (-1 = unlimited)
    /// </summary>
    public int MaxRoles { get; set; } = -1;

    /// <summary>
    /// Maximum sub-tenants allowed (-1 = unlimited)
    /// </summary>
    public int MaxSubTenants { get; set; } = -1;

    // ===== SECURITY SETTINGS =====

    /// <summary>
    /// Minimum password length
    /// </summary>
    public int PasswordMinLength { get; set; } = 8;

    /// <summary>
    /// Require uppercase letter in password
    /// </summary>
    public bool PasswordRequireUppercase { get; set; } = true;

    /// <summary>
    /// Require lowercase letter in password
    /// </summary>
    public bool PasswordRequireLowercase { get; set; }

    /// <summary>
    /// Require number in password
    /// </summary>
    public bool PasswordRequireNumber { get; set; } = true;

    /// <summary>
    /// Require special character in password
    /// </summary>
    public bool PasswordRequireSpecial { get; set; }

    /// <summary>
    /// Number of previous passwords remembered to prevent reuse (0..24)
    /// </summary>
    public int PasswordHistoryCount { get; set; } = 5;

    /// <summary>
    /// Reject passwords found on the embedded breached/common password denylist
    /// </summary>
    public bool CheckBreachedPasswords { get; set; } = true;

    /// <summary>
    /// Days until password expires (null = never)
    /// </summary>
    public int? PasswordExpiryDays { get; set; }

    /// <summary>
    /// Failed login attempts before lockout
    /// </summary>
    public int LoginLockoutThreshold { get; set; } = 5;

    /// <summary>
    /// Lockout duration in minutes
    /// </summary>
    public int LoginLockoutMinutes { get; set; } = 15;

    /// <summary>
    /// Require 2FA for all admins
    /// </summary>
    public bool Require2FA { get; set; }

    // ===== AUDIT SETTINGS =====

    /// <summary>
    /// Days to keep audit logs
    /// </summary>
    public int AuditRetentionDays { get; set; } = 90;

    /// <summary>
    /// Enable audit logging
    /// </summary>
    public bool AuditEnabled { get; set; } = true;

    // ===== BRANDING SETTINGS =====

    /// <summary>
    /// Tenant logo URL
    /// </summary>
    [MaxLength(500)]
    public string? LogoUrl { get; set; }

    /// <summary>
    /// Primary theme color (hex)
    /// </summary>
    [MaxLength(20)]
    public string? PrimaryColor { get; set; }

    /// <summary>
    /// Company display name (for branding)
    /// </summary>
    [MaxLength(200)]
    public string? CompanyName { get; set; }

    /// <summary>
    /// Secondary/accent theme color (hex) for login page gradients.
    /// </summary>
    [MaxLength(20)]
    public string? SecondaryColor { get; set; }

    /// <summary>
    /// Custom browser tab favicon URL. Falls back to system favicon if null.
    /// </summary>
    [MaxLength(500)]
    public string? FaviconUrl { get; set; }

    /// <summary>
    /// Custom hero headline on the login page left panel.
    /// Falls back to system default if null.
    /// </summary>
    [MaxLength(200)]
    public string? LoginHeadline { get; set; }

    /// <summary>
    /// Custom tagline/subtitle below the login headline.
    /// Falls back to system default if null.
    /// </summary>
    [MaxLength(500)]
    public string? LoginSubtitle { get; set; }

    // ===== IDENTITY PROVIDER SETTINGS =====

    /// <summary>
    /// Controls how identity providers are shown on the tenant's login page.
    /// "inherit" (default) — Show all global IdPs + tenant's own. Tenant shadows global by slug.
    /// "custom" — Show ONLY tenant-configured IdPs. Global hidden entirely.
    /// </summary>
    [MaxLength(20)]
    public string IdentityProviderMode { get; set; } = "inherit";

    // ===== CUSTOMIZATION SYSTEM =====

    /// <summary>
    /// Consolidated login branding configuration (layout, card, buttons, fonts, background, animation, overlay, SSO layout, content blocks).
    /// Versioned JSON blob — always read/written together. Contains _schemaVersion.
    /// </summary>
    [MaxLength(20000)]
    public string? LoginBrandingJson { get; set; }

    /// <summary>
    /// Dashboard theme defaults for this tenant (colors, tokens, component styles).
    /// Versioned JSON blob. Overrides system defaults. Contains _schemaVersion.
    /// </summary>
    [MaxLength(20000)]
    public string? DashboardThemeJson { get; set; }

    /// <summary>
    /// Unpublished draft of dashboard theme changes.
    /// Auto-saved by studio every 5s. Applied to DashboardThemeJson on publish. Cleared on publish or discard.
    /// </summary>
    [MaxLength(20000)]
    public string? DraftDashboardThemeJson { get; set; }

    /// <summary>
    /// JSON array of allowed layout slugs for this tenant (edition-gated).
    /// Empty/null = all layouts allowed by edition.
    /// </summary>
    [MaxLength(5000)]
    public string? AllowedLayoutsJson { get; set; }

    /// <summary>
    /// Whether admins in this tenant can override the dashboard theme for themselves.
    /// Controlled by tenant admin. Overrides are validated against AllowedAdminSettingsJson.
    /// </summary>
    public bool AllowAdminThemeOverride { get; set; }

    /// <summary>
    /// Path-based whitelist for admin theme overrides.
    /// JSON with allowedPaths array. Only listed paths can be overridden by individual admins.
    /// </summary>
    [MaxLength(5000)]
    public string? AllowedAdminSettingsJson { get; set; }

    /// <summary>
    /// Unpublished draft of login branding changes.
    /// Saved via studio, applied on publish. Cleared on publish or discard.
    /// </summary>
    [MaxLength(20000)]
    public string? DraftBrandingJson { get; set; }

    /// <summary>
    /// Per-language text overrides for login page strings.
    /// Versioned JSON blob. Contains _schemaVersion.
    /// </summary>
    [MaxLength(10000)]
    public string? LoginTextOverridesJson { get; set; }

    /// <summary>
    /// Custom feature cards/highlights shown on login page sidebar.
    /// Versioned JSON blob. Contains _schemaVersion.
    /// </summary>
    [MaxLength(5000)]
    public string? CustomFeaturesJson { get; set; }

    /// <summary>
    /// Block and widget assignments per slot (login slots in v1, dashboard slots in v2).
    /// JSON with slot IDs → arrays of block/widget entries. Contains _schemaVersion.
    /// </summary>
    [MaxLength(10000)]
    public string? SlotConfigJson { get; set; }

    /// <summary>
    /// Per-auth-page branding overrides (register, forgot-password, reset-password, verify-2fa, etc.).
    /// Each page can inherit login branding or define custom headline, subtitle, layout, and content blocks.
    /// Versioned JSON blob. Contains _schemaVersion + pages object.
    /// </summary>
    [MaxLength(15000)]
    public string? AuthPagesBrandingJson { get; set; }

    /// <summary>
    /// Unpublished draft of auth pages branding overrides.
    /// Saved via studio, applied on publish. Cleared on publish or discard.
    /// </summary>
    [MaxLength(15000)]
    public string? DraftAuthPagesBrandingJson { get; set; }

    /// <summary>
    /// Link to Terms of Service page, shown on login footer.
    /// </summary>
    [MaxLength(500)]
    public string? TermsOfServiceUrl { get; set; }

    /// <summary>
    /// Link to Privacy Policy page, shown on login footer.
    /// </summary>
    [MaxLength(500)]
    public string? PrivacyPolicyUrl { get; set; }

    /// <summary>
    /// Optimistic concurrency version. Incremented on every publish.
    /// Clients must send expectedVersion on publish — server returns 409 if stale.
    /// </summary>
    public int SettingsVersion { get; set; }

    /// <summary>
    /// Emergency safe mode. When true, all tenant branding is bypassed and platform defaults are used.
    /// Only system admins can toggle this.
    /// </summary>
    public bool IsSafeMode { get; set; }

    // ===== NAVIGATION =====
    /// <summary>Navigation property to the owning tenant.</summary>
    public virtual Tenant Tenant { get; set; } = null!;

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
