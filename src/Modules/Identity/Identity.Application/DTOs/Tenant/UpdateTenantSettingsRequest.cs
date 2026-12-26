using Identity.Domain.Enums;

namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Request to update tenant settings
/// </summary>
public record UpdateTenantSettingsRequest
{
    /// <summary>Gets or sets the optimistic concurrency token for concurrent update protection.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets or sets the optional cryptographic Sudo step-up token.</summary>
    public string? StepUpToken { get; set; }

    /// <summary>Null leaves the legacy Venue operational scope policy property unchanged.</summary>
    public VenueOperatorScopeMode? VenueOperatorScopeMode { get; init; }

    /// <summary>Domain-neutral operational scope policy alias; takes precedence over <see cref="VenueOperatorScopeMode"/> when provided.</summary>
    public VenueOperatorScopeMode? OperationalScopeMode { get; init; }

    /// <summary>Resolves the effective operational scope mode from neutral or legacy fields.</summary>
    public VenueOperatorScopeMode? ResolveOperationalScopeMode() =>
        OperationalScopeMode ?? VenueOperatorScopeMode;

    // Quota settings (null = don't change)
    /// <summary>Gets the maximum administrator count allowed for the tenant (-1 for unlimited).</summary>
    public int? MaxAdmins { get; init; }

    /// <summary>Gets the maximum custom role count allowed for the tenant (-1 for unlimited).</summary>
    public int? MaxRoles { get; init; }

    /// <summary>Gets the maximum child sub-tenant count allowed for the tenant (-1 for unlimited).</summary>
    public int? MaxSubTenants { get; init; }

    // Security settings (null = don't change)
    /// <summary>Gets the minimum required password length.</summary>
    public int? PasswordMinLength { get; init; }

    /// <summary>Gets a value indicating whether passwords must contain at least one uppercase letter.</summary>
    public bool? PasswordRequireUppercase { get; init; }

    /// <summary>Gets a value indicating whether passwords must contain at least one lowercase letter.</summary>
    public bool? PasswordRequireLowercase { get; init; }

    /// <summary>Gets a value indicating whether passwords must contain at least one numeric digit.</summary>
    public bool? PasswordRequireNumber { get; init; }

    /// <summary>Gets a value indicating whether passwords must contain at least one special character.</summary>
    public bool? PasswordRequireSpecial { get; init; }

    /// <summary>Gets the number of previous passwords remembered to prevent reuse (0..24).</summary>
    public int? PasswordHistoryCount { get; init; }

    /// <summary>Gets a value indicating whether breached/common password screening is enabled.</summary>
    public bool? CheckBreachedPasswords { get; init; }

    /// <summary>Gets the number of days after which passwords expire, or null for no expiration.</summary>
    public int? PasswordExpiryDays { get; init; }

    /// <summary>Gets the number of consecutive failed login attempts before account lockout.</summary>
    public int? LoginLockoutThreshold { get; init; }

    /// <summary>Gets the lockout duration in minutes after exceeding failed login attempts.</summary>
    public int? LoginLockoutMinutes { get; init; }

    /// <summary>Gets a value indicating whether two-factor authentication is mandatory for tenant accounts.</summary>
    public bool? Require2FA { get; init; }

    // Audit settings (null = don't change)
    /// <summary>Gets the number of days audit log records are retained.</summary>
    public int? AuditRetentionDays { get; init; }

    /// <summary>Gets a value indicating whether audit logging is enabled for the tenant.</summary>
    public bool? AuditEnabled { get; init; }

    // Branding settings (null = don't change)
    /// <summary>Gets the custom brand logo image URL.</summary>
    public string? LogoUrl { get; init; }

    /// <summary>Gets the custom primary brand hex color (<c>#RRGGBB</c>).</summary>
    public string? PrimaryColor { get; init; }

    /// <summary>Gets the custom tenant company display name.</summary>
    public string? CompanyName { get; init; }

    /// <summary>Gets the custom secondary brand hex color (<c>#RRGGBB</c>).</summary>
    public string? SecondaryColor { get; init; }

    /// <summary>Gets the custom browser favicon URL.</summary>
    public string? FaviconUrl { get; init; }

    /// <summary>Gets the custom headline text shown on the tenant login screen.</summary>
    public string? LoginHeadline { get; init; }

    /// <summary>Gets the custom subtitle text shown on the tenant login screen.</summary>
    public string? LoginSubtitle { get; init; }

    // Identity Provider settings (null = don't change)
    /// <summary>Gets the external identity provider inheritance mode (e.g., inherit, custom).</summary>
    public string? IdentityProviderMode { get; init; }

    // Customization settings (null = don't change)
    /// <summary>Gets the serialized login page visual branding JSON payload.</summary>
    public string? LoginBrandingJson { get; init; }

    /// <summary>Gets the serialized dashboard theme tokens JSON payload.</summary>
    public string? DashboardThemeJson { get; init; }

    /// <summary>Gets the typed tenant default UI theme mode ("light", "dark", or "system").</summary>
    public string? DefaultThemeMode { get; init; }

    /// <summary>Gets the typed tenant default interface language code ("en" or "ar").</summary>
    public string? DefaultLanguage { get; init; }

    /// <summary>Gets the typed tenant default sidebar collapsed state.</summary>
    public bool? DefaultSidebarCollapsed { get; init; }

    /// <summary>Gets the JSON list of allowed login layouts for the tenant.</summary>
    public string? AllowedLayoutsJson { get; init; }

    /// <summary>Gets a value indicating whether administrators may customize their personal UI theme.</summary>
    public bool? AllowAdminThemeOverride { get; init; }

    /// <summary>Gets the typed policy indicating whether individual users may override tenant display defaults.</summary>
    public bool? AllowUserPreferenceOverride { get; init; }

    /// <summary>Gets the JSON specification of settings administrators are permitted to override.</summary>
    public string? AllowedAdminSettingsJson { get; init; }

    /// <summary>Gets the typed JSON path allowlist of personal preferences users are permitted to override.</summary>
    public string? AllowedUserPreferencePathsJson { get; init; }

    /// <summary>Gets the serialized unpublished draft login branding JSON payload.</summary>
    public string? DraftBrandingJson { get; init; }

    /// <summary>Gets the serialized unpublished draft dashboard theme JSON payload.</summary>
    public string? DraftDashboardThemeJson { get; init; }

    /// <summary>Gets the JSON map of localized login screen copy overrides.</summary>
    public string? LoginTextOverridesJson { get; init; }

    /// <summary>Gets the serialized custom feature showcase blocks JSON for auth pages.</summary>
    public string? CustomFeaturesJson { get; init; }

    /// <summary>Gets the serialized slot configuration JSON payload.</summary>
    public string? SlotConfigJson { get; init; }

    /// <summary>Gets the per-page authentication branding overrides JSON payload.</summary>
    public string? AuthPagesBrandingJson { get; init; }

    /// <summary>Gets the unpublished draft per-page authentication branding overrides JSON.</summary>
    public string? DraftAuthPagesBrandingJson { get; init; }

    /// <summary>Gets the tenant-specific Terms of Service link URL.</summary>
    public string? TermsOfServiceUrl { get; init; }

    /// <summary>Gets the tenant-specific Privacy Policy link URL.</summary>
    public string? PrivacyPolicyUrl { get; init; }

    /// <summary>Gets the tenant authentication enforcement mode (Hybrid or SsoOnly).</summary>
    public Identity.Domain.Enums.TenantAuthenticationMode? AuthenticationMode { get; init; }

    /// <summary>Gets whether owner break-glass local login is permitted when SsoOnly is active.</summary>
    public bool? AllowOwnerBreakGlassLocalLogin { get; init; }
}
