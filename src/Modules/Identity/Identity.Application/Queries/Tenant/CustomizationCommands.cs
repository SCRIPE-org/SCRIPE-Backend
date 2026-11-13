using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Queries.Tenant;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// BRANDING LIFECYCLE COMMANDS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Publish draft branding to live with optimistic concurrency.
/// ExpectedVersion must match current SettingsVersion or returns 409.
/// </summary>
public sealed record PublishTenantBrandingCommand(int ExpectedVersion) : IQuery<Result>;

/// <summary>Discard the current draft branding (tenant or system level).</summary>
/// <summary>
/// Represents the DiscardDraftBrandingCommand type.
/// </summary>
public sealed record DiscardDraftBrandingCommand() : IQuery<Result>;

/// <summary>Toggle safe mode for a specific tenant (system admin only).</summary>
/// <summary>
/// Represents the ToggleSafeModeCommand type.
/// </summary>
public sealed record ToggleSafeModeCommand(string TenantId, bool Enable) : IQuery<Result>;

/// <summary>Rollback branding to a previous version using audit log.</summary>
/// <summary>
/// Represents the RollbackTenantSettingsCommand type.
/// </summary>
public sealed record RollbackTenantSettingsCommand(int TargetVersion) : IQuery<Result>;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// SETTINGS UPDATE COMMANDS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Update system-level customization defaults (system admin only).</summary>
/// <summary>
/// Represents the UpdateSystemSettingsCommand type.
/// </summary>
public sealed record UpdateSystemSettingsCommand(
    string? DefaultThemeJson = null,
    string? LayoutCatalogJson = null,
    string? SlotRegistryJson = null,
    string? LoginBrandingJson = null,
    string? SlotConfigJson = null,
    string? DraftBrandingJson = null,
    string? DefaultCompanyName = null,
    string? DefaultLogoUrl = null,
    string? DefaultFaviconUrl = null,
    string? DefaultLoginHeadline = null,
    string? DefaultLoginSubtitle = null,
    string? DefaultPrimaryColor = null,
    string? DefaultSecondaryColor = null,
    string? DefaultTermsOfServiceUrl = null,
    string? DefaultPrivacyPolicyUrl = null,
    string? DashboardThemeJson = null,
    string? DraftDashboardThemeJson = null
) : IQuery<Result>
{
    public byte[]? RowVersion { get; set; }
}

/// <summary>Update current admin's personal settings (per-admin preferences).</summary>
/// <summary>
/// Represents the UpdateCurrentAdminSettingsCommand type.
/// </summary>
public sealed record UpdateCurrentAdminSettingsCommand(string? AdminSettingsJson = null)
    : IQuery<Result>
{
    public byte[]? RowVersion { get; set; }
}

/// <summary>
/// Update settings for a specific tenant (system admin drilldown).
/// Uses encrypted TenantId. All fields optional — only provided values are updated.
/// </summary>
public sealed record UpdateTenantSettingsCommand(
    string TenantId,
    // Quotas
    int? MaxAdmins = null,
    int? MaxRoles = null,
    int? MaxSubTenants = null,
    // Security
    int? PasswordMinLength = null,
    bool? PasswordRequireUppercase = null,
    bool? PasswordRequireNumber = null,
    bool? PasswordRequireSpecial = null,
    int? PasswordExpiryDays = null,
    int? LoginLockoutThreshold = null,
    int? LoginLockoutMinutes = null,
    bool? Require2FA = null,
    int? AuditRetentionDays = null,
    bool? AuditEnabled = null,
    // Branding
    string? LogoUrl = null,
    string? PrimaryColor = null,
    string? CompanyName = null,
    string? SecondaryColor = null,
    string? FaviconUrl = null,
    string? LoginHeadline = null,
    string? LoginSubtitle = null,
    string? IdentityProviderMode = null,
    // Customization
    string? LoginBrandingJson = null,
    string? DashboardThemeJson = null,
    string? AllowedLayoutsJson = null,
    bool? AllowAdminThemeOverride = null,
    string? AllowedAdminSettingsJson = null,
    string? DraftBrandingJson = null,
    string? LoginTextOverridesJson = null,
    string? CustomFeaturesJson = null,
    string? SlotConfigJson = null,
    string? TermsOfServiceUrl = null,
    string? PrivacyPolicyUrl = null,
    string? DraftDashboardThemeJson = null,
    Identity.Domain.Enums.VenueOperatorScopeMode? VenueOperatorScopeMode = null
) : IQuery<Result>
{
    public byte[]? RowVersion { get; set; }
}

/// <summary>
/// Update settings for the current user's own tenant (self-service).
/// System admin routes these to system settings automatically.
/// All fields optional — only provided values are updated.
/// </summary>
public sealed record UpdateCurrentTenantSettingsCommand(
    // Quotas
    int? MaxAdmins = null,
    int? MaxRoles = null,
    int? MaxSubTenants = null,
    // Security
    int? PasswordMinLength = null,
    bool? PasswordRequireUppercase = null,
    bool? PasswordRequireNumber = null,
    bool? PasswordRequireSpecial = null,
    int? PasswordExpiryDays = null,
    int? LoginLockoutThreshold = null,
    int? LoginLockoutMinutes = null,
    bool? Require2FA = null,
    int? AuditRetentionDays = null,
    bool? AuditEnabled = null,
    // Branding
    string? LogoUrl = null,
    string? PrimaryColor = null,
    string? CompanyName = null,
    string? SecondaryColor = null,
    string? FaviconUrl = null,
    string? LoginHeadline = null,
    string? LoginSubtitle = null,
    string? IdentityProviderMode = null,
    // Customization
    string? LoginBrandingJson = null,
    string? DashboardThemeJson = null,
    string? AllowedLayoutsJson = null,
    bool? AllowAdminThemeOverride = null,
    string? AllowedAdminSettingsJson = null,
    string? DraftBrandingJson = null,
    string? LoginTextOverridesJson = null,
    string? CustomFeaturesJson = null,
    string? SlotConfigJson = null,
    string? AuthPagesBrandingJson = null,
    string? DraftAuthPagesBrandingJson = null,
    string? TermsOfServiceUrl = null,
    string? PrivacyPolicyUrl = null,
    string? DraftDashboardThemeJson = null,
    Identity.Domain.Enums.VenueOperatorScopeMode? VenueOperatorScopeMode = null
) : IQuery<Result>
{
    public byte[]? RowVersion { get; set; }
}
