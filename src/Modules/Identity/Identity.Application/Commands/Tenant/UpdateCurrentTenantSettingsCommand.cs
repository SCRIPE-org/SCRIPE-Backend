using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Tenant;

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
    Identity.Domain.Enums.VenueOperatorScopeMode? VenueOperatorScopeMode = null,
    bool? PasswordRequireLowercase = null,
    int? PasswordHistoryCount = null,
    bool? CheckBreachedPasswords = null
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when current tenant or system settings change.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Tenant:", "TenantSettings:", "TenantBranding:", "SystemSettings:"];

    /// <summary>Gets or sets the optimistic concurrency token for settings updates.</summary>
    public byte[]? RowVersion { get; set; }
}
