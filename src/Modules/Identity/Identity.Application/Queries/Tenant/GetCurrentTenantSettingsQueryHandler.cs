using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Services;
using Identity.Application.Validation;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetCurrentTenantSettingsQuery - get settings for current user's tenant
/// Requires: tenant_settings.view permission
/// </summary>
public sealed class GetCurrentTenantSettingsQueryHandler
    : IRequestHandler<GetCurrentTenantSettingsQuery, Result<TenantSettingsResponse>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICustomizationRepository _customizationRepo;
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentTenantSettingsQueryHandler"/>.
    /// </summary>
    public GetCurrentTenantSettingsQueryHandler(
        ITenantRepository tenantRepository,
        ICustomizationRepository customizationRepo,
        ISecurityPolicyService securityPolicyService,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _customizationRepo = customizationRepo;
        _securityPolicyService = securityPolicyService;
        _currentUser = currentUser;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetCurrentTenantSettingsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<TenantSettingsResponse>> Handle(
        GetCurrentTenantSettingsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            if (
                _currentUser.ContextTenantId.HasValue
                || !AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser)
                || !AccountScopePolicyHelper.HasPermission(_currentUser, "system_settings.view")
            )
            {
                return AccountScopePolicyHelper.Forbidden(_l);
            }

            // System admin → return effective system defaults as tenant settings
            var sysSettings = await _customizationRepo.GetSystemSettingsAsync(ct);
            var systemPolicy = await _securityPolicyService.GetEffectivePolicyAsync(null, ct);
            return new TenantSettingsResponse
            {
                Mode = "system",
                VenueOperatorScopeMode = Identity.Domain.Enums.VenueOperatorScopeMode.TenantWide,
                // Quotas — use unlimited defaults for system level
                MaxAdmins = -1,
                MaxRoles = -1,
                MaxSubTenants = -1,
                // Security defaults
                PasswordMinLength = systemPolicy.Password.MinLength,
                PasswordRequireUppercase = systemPolicy.Password.RequireUppercase,
                PasswordRequireLowercase = systemPolicy.Password.RequireLowercase,
                PasswordRequireNumber = systemPolicy.Password.RequireDigit,
                PasswordRequireSpecial = systemPolicy.Password.RequireSpecial,
                PasswordHistoryCount = systemPolicy.Password.HistoryCount,
                CheckBreachedPasswords = systemPolicy.Password.CheckBreachedPasswords,
                PasswordExpiryDays = systemPolicy.Password.ExpiryDays,
                LoginLockoutThreshold = systemPolicy.Lockout.MaxAttempts,
                LoginLockoutMinutes = systemPolicy.Lockout.LockoutMinutes,
                Require2FA = systemPolicy.Mfa.Require2FA,
                AuditRetentionDays = 90,
                AuditEnabled = true,
                // Branding: from system settings
                LogoUrl = sysSettings?.DefaultLogoUrl,
                PrimaryColor = sysSettings?.DefaultPrimaryColor,
                CompanyName = sysSettings?.DefaultCompanyName,
                SecondaryColor = sysSettings?.DefaultSecondaryColor,
                FaviconUrl = sysSettings?.DefaultFaviconUrl,
                LoginHeadline = sysSettings?.DefaultLoginHeadline,
                LoginSubtitle = sysSettings?.DefaultLoginSubtitle,
                IdentityProviderMode = "inherit",
                // Customization: from system settings
                LoginBrandingJson = sysSettings?.LoginBrandingJson,
                DraftBrandingJson = sysSettings?.DraftBrandingJson,
                DashboardThemeJson = sysSettings?.DashboardThemeJson,
                DefaultThemeMode = TenantDisplayDefaultsHelper.TryExtractThemeMode(
                    sysSettings?.DashboardThemeJson
                ),
                DefaultLanguage = TenantDisplayDefaultsHelper.TryExtractLanguage(
                    sysSettings?.DashboardThemeJson
                ),
                DefaultSidebarCollapsed = TenantDisplayDefaultsHelper.TryExtractSidebarCollapsed(
                    sysSettings?.DashboardThemeJson
                ) ?? false,
                AllowAdminThemeOverride = true,
                AllowUserPreferenceOverride = true,
                DraftDashboardThemeJson = sysSettings?.DraftDashboardThemeJson,
                SlotConfigJson = sysSettings?.SlotConfigJson,
                TermsOfServiceUrl = sysSettings?.DefaultTermsOfServiceUrl,
                PrivacyPolicyUrl = sysSettings?.DefaultPrivacyPolicyUrl,
                SettingsVersion = sysSettings?.SettingsVersion ?? 0,
                IsSafeMode = false,
                AuthenticationMode = Identity.Domain.Enums.TenantAuthenticationMode.Hybrid,
                AllowOwnerBreakGlassLocalLogin = true,
                RowVersion = sysSettings?.RowVersion,
            };
        }

        var tenant = await _tenantRepository.GetByIdWithSettingsReadOnlyAsync(tenantId.Value, ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Get effective inherited settings recursively (max depth 10 with cycle guard) and reconciled policy
        var settings = tenant.Settings
            ?? await _securityPolicyService.GetEffectiveTenantSettingsAsync(tenantId.Value, ct);
        var effectivePolicy = await _securityPolicyService.GetEffectivePolicyAsync(
            tenantId.Value,
            ct
        );

        // Get system settings for fallback on branding fields
        var systemSettings = await _customizationRepo.GetSystemSettingsAsync(ct);

        return new TenantSettingsResponse
        {
            VenueOperatorScopeMode = settings?.VenueOperatorScopeMode
                ?? Identity.Domain.Enums.VenueOperatorScopeMode.TenantWide,
            MaxAdmins = settings?.MaxAdmins ?? -1,
            MaxRoles = settings?.MaxRoles ?? -1,
            MaxSubTenants = settings?.MaxSubTenants ?? -1,
            PasswordMinLength = effectivePolicy.Password.MinLength,
            PasswordRequireUppercase = effectivePolicy.Password.RequireUppercase,
            PasswordRequireLowercase = effectivePolicy.Password.RequireLowercase,
            PasswordRequireNumber = effectivePolicy.Password.RequireDigit,
            PasswordRequireSpecial = effectivePolicy.Password.RequireSpecial,
            PasswordHistoryCount = effectivePolicy.Password.HistoryCount,
            CheckBreachedPasswords = effectivePolicy.Password.CheckBreachedPasswords,
            PasswordExpiryDays = effectivePolicy.Password.ExpiryDays,
            LoginLockoutThreshold = effectivePolicy.Lockout.MaxAttempts,
            LoginLockoutMinutes = effectivePolicy.Lockout.LockoutMinutes,
            Require2FA = effectivePolicy.Mfa.Require2FA,
            AuditRetentionDays = settings?.AuditRetentionDays ?? 90,
            AuditEnabled = settings?.AuditEnabled ?? true,
            // Branding: tenant → system defaults
            LogoUrl = settings?.LogoUrl ?? systemSettings?.DefaultLogoUrl,
            PrimaryColor = TenantSettingsColorRules.NormalizeReadableHexColor(
                settings?.PrimaryColor ?? systemSettings?.DefaultPrimaryColor
            ),
            CompanyName = settings?.CompanyName ?? systemSettings?.DefaultCompanyName,
            SecondaryColor = TenantSettingsColorRules.NormalizeReadableHexColor(
                settings?.SecondaryColor ?? systemSettings?.DefaultSecondaryColor
            ),
            FaviconUrl = settings?.FaviconUrl ?? systemSettings?.DefaultFaviconUrl,
            LoginHeadline = settings?.LoginHeadline ?? systemSettings?.DefaultLoginHeadline,
            LoginSubtitle = settings?.LoginSubtitle ?? systemSettings?.DefaultLoginSubtitle,
            IdentityProviderMode = settings?.IdentityProviderMode ?? "inherit",
            // Customization: tenant → system defaults
            LoginBrandingJson = settings?.LoginBrandingJson ?? systemSettings?.LoginBrandingJson,
            DashboardThemeJson = settings?.DashboardThemeJson ?? systemSettings?.DashboardThemeJson,
            DefaultThemeMode = TenantDisplayDefaultsHelper.ResolveThemeMode(
                settings?.DefaultThemeMode,
                settings?.DashboardThemeJson ?? systemSettings?.DashboardThemeJson
            ),
            DefaultLanguage = TenantDisplayDefaultsHelper.ResolveLanguage(
                settings?.DefaultLanguage,
                settings?.DashboardThemeJson ?? systemSettings?.DashboardThemeJson
            ),
            DefaultSidebarCollapsed = TenantDisplayDefaultsHelper.ResolveSidebarCollapsed(
                settings?.DefaultSidebarCollapsed,
                settings?.DashboardThemeJson ?? systemSettings?.DashboardThemeJson
            ),
            AllowedLayoutsJson = settings?.AllowedLayoutsJson,
            AllowAdminThemeOverride = settings?.AllowUserPreferenceOverride
                ?? settings?.AllowAdminThemeOverride
                ?? false,
            AllowUserPreferenceOverride = settings?.AllowUserPreferenceOverride
                ?? settings?.AllowAdminThemeOverride
                ?? false,
            AllowedAdminSettingsJson =
                TenantDisplayDefaultsHelper.ResolveAllowedUserPreferencePathsJson(
                    settings?.AllowedUserPreferencePathsJson,
                    settings?.AllowedAdminSettingsJson
                ),
            AllowedUserPreferencePathsJson =
                TenantDisplayDefaultsHelper.ResolveAllowedUserPreferencePathsJson(
                    settings?.AllowedUserPreferencePathsJson,
                    settings?.AllowedAdminSettingsJson
                ),
            DraftBrandingJson = settings?.DraftBrandingJson,
            DraftDashboardThemeJson = settings?.DraftDashboardThemeJson,
            LoginTextOverridesJson = settings?.LoginTextOverridesJson,
            CustomFeaturesJson = settings?.CustomFeaturesJson,
            SlotConfigJson = settings?.SlotConfigJson ?? systemSettings?.SlotConfigJson,
            TermsOfServiceUrl = settings?.TermsOfServiceUrl
                ?? systemSettings?.DefaultTermsOfServiceUrl,
            PrivacyPolicyUrl = settings?.PrivacyPolicyUrl
                ?? systemSettings?.DefaultPrivacyPolicyUrl,
            SettingsVersion = settings?.SettingsVersion ?? 0,
            IsSafeMode = settings?.IsSafeMode ?? false,
            AuthenticationMode = settings?.AuthenticationMode
                ?? Identity.Domain.Enums.TenantAuthenticationMode.Hybrid,
            AllowOwnerBreakGlassLocalLogin = settings?.AllowOwnerBreakGlassLocalLogin ?? true,
            RowVersion = tenant.Settings is not null
                ? tenant.Settings.RowVersion
                : tenant.RowVersion,
        };
    }
}
