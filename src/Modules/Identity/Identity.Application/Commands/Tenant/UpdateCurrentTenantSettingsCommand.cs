using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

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
    bool? CheckBreachedPasswords = null,
    Identity.Domain.Enums.TenantAuthenticationMode? AuthenticationMode = null,
    bool? AllowOwnerBreakGlassLocalLogin = null,
    string? DefaultThemeMode = null,
    string? DefaultLanguage = null,
    bool? DefaultSidebarCollapsed = null,
    bool? AllowUserPreferenceOverride = null,
    string? AllowedUserPreferencePathsJson = null
) : ICommand, IInvalidatesCache, IIdempotentCommand, ISovereignSudoProtectedCommand
{
    /// <inheritdoc />
    public string? StepUpToken { get; init; }

    /// <summary>
    /// Enforces strict Sudo elevation strictly when security-policy, authentication, audit,
    /// or operational scope fields are modified, keeping routine branding edits frictionless.
    /// </summary>
    public bool EnforceStrictStepUp =>
        PasswordMinLength.HasValue
        || PasswordRequireUppercase.HasValue
        || PasswordRequireLowercase.HasValue
        || PasswordRequireNumber.HasValue
        || PasswordRequireSpecial.HasValue
        || PasswordExpiryDays.HasValue
        || PasswordHistoryCount.HasValue
        || CheckBreachedPasswords.HasValue
        || LoginLockoutThreshold.HasValue
        || LoginLockoutMinutes.HasValue
        || Require2FA.HasValue
        || AuditRetentionDays.HasValue
        || AuditEnabled.HasValue
        || !string.IsNullOrWhiteSpace(IdentityProviderMode)
        || VenueOperatorScopeMode.HasValue
        || AuthenticationMode.HasValue
        || AllowOwnerBreakGlassLocalLogin.HasValue;

    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when current tenant or system settings change.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["TenantSettings:", "TenantBranding:", "SystemSettings:"];

    /// <summary>Gets or sets the optimistic concurrency token for settings updates.</summary>
    public byte[]? RowVersion { get; set; }
}
