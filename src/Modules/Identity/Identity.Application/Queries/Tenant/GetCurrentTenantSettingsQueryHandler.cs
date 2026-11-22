using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Services;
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
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentTenantSettingsQueryHandler"/>.
    /// </summary>
    /// <param name="tenantRepository">Repository for querying tenant aggregates and hierarchy relationships.</param>
    /// <param name="customizationRepo">Repository for querying tenant and system customization settings.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetCurrentTenantSettingsQueryHandler(
        ITenantRepository tenantRepository,
        ICustomizationRepository customizationRepo,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _customizationRepo = customizationRepo;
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

            // System admin → return system defaults as tenant settings
            var sysSettings = await _customizationRepo.GetSystemSettingsAsync(ct);
            return new TenantSettingsResponse
            {
                Mode = "system",
                VenueOperatorScopeMode = Identity.Domain.Enums.VenueOperatorScopeMode.TenantWide,
                // Quotas — use unlimited defaults for system level
                MaxAdmins = -1,
                MaxRoles = -1,
                MaxSubTenants = -1,
                // Security defaults
                PasswordMinLength = 8,
                PasswordRequireUppercase = true,
                PasswordRequireNumber = true,
                PasswordRequireSpecial = false,
                LoginLockoutThreshold = 5,
                LoginLockoutMinutes = 15,
                Require2FA = false,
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
                DraftDashboardThemeJson = sysSettings?.DraftDashboardThemeJson,
                SlotConfigJson = sysSettings?.SlotConfigJson,
                TermsOfServiceUrl = sysSettings?.DefaultTermsOfServiceUrl,
                PrivacyPolicyUrl = sysSettings?.DefaultPrivacyPolicyUrl,
                SettingsVersion = sysSettings?.SettingsVersion ?? 0,
                IsSafeMode = false,
            };
        }

        // Fetch tenant with settings and parent settings (for inheritance)
        var tenant = await _tenantRepository.GetByIdAsync(
            tenantId.Value,
            ["Settings", "ParentTenant.Settings"],
            ct
        );
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Get effective settings (with inheritance)
        var settings = GetEffectiveSettings(tenant);

        // Get system settings for fallback on branding fields
        var systemSettings = await _customizationRepo.GetSystemSettingsAsync(ct);

        return new TenantSettingsResponse
        {
            VenueOperatorScopeMode =
                settings?.VenueOperatorScopeMode
                ?? Identity.Domain.Enums.VenueOperatorScopeMode.TenantWide,
            MaxAdmins = settings?.MaxAdmins ?? -1,
            MaxRoles = settings?.MaxRoles ?? -1,
            MaxSubTenants = settings?.MaxSubTenants ?? -1,
            PasswordMinLength = settings?.PasswordMinLength ?? 8,
            PasswordRequireUppercase = settings?.PasswordRequireUppercase ?? true,
            PasswordRequireNumber = settings?.PasswordRequireNumber ?? true,
            PasswordRequireSpecial = settings?.PasswordRequireSpecial ?? false,
            PasswordExpiryDays = settings?.PasswordExpiryDays,
            LoginLockoutThreshold = settings?.LoginLockoutThreshold ?? 5,
            LoginLockoutMinutes = settings?.LoginLockoutMinutes ?? 15,
            Require2FA = settings?.Require2FA ?? false,
            AuditRetentionDays = settings?.AuditRetentionDays ?? 90,
            AuditEnabled = settings?.AuditEnabled ?? true,
            // Branding: tenant → system defaults
            LogoUrl = settings?.LogoUrl ?? systemSettings?.DefaultLogoUrl,
            PrimaryColor = settings?.PrimaryColor ?? systemSettings?.DefaultPrimaryColor,
            CompanyName = settings?.CompanyName ?? systemSettings?.DefaultCompanyName,
            SecondaryColor = settings?.SecondaryColor ?? systemSettings?.DefaultSecondaryColor,
            FaviconUrl = settings?.FaviconUrl ?? systemSettings?.DefaultFaviconUrl,
            LoginHeadline = settings?.LoginHeadline ?? systemSettings?.DefaultLoginHeadline,
            LoginSubtitle = settings?.LoginSubtitle ?? systemSettings?.DefaultLoginSubtitle,
            IdentityProviderMode = settings?.IdentityProviderMode ?? "inherit",
            // Customization: tenant → system defaults
            LoginBrandingJson = settings?.LoginBrandingJson ?? systemSettings?.LoginBrandingJson,
            DashboardThemeJson = settings?.DashboardThemeJson ?? systemSettings?.DashboardThemeJson,
            AllowedLayoutsJson = settings?.AllowedLayoutsJson,
            AllowAdminThemeOverride = settings?.AllowAdminThemeOverride ?? false,
            AllowedAdminSettingsJson = settings?.AllowedAdminSettingsJson,
            DraftBrandingJson = settings?.DraftBrandingJson,
            DraftDashboardThemeJson = settings?.DraftDashboardThemeJson,
            LoginTextOverridesJson = settings?.LoginTextOverridesJson,
            CustomFeaturesJson = settings?.CustomFeaturesJson,
            SlotConfigJson = settings?.SlotConfigJson ?? systemSettings?.SlotConfigJson,
            TermsOfServiceUrl =
                settings?.TermsOfServiceUrl ?? systemSettings?.DefaultTermsOfServiceUrl,
            PrivacyPolicyUrl =
                settings?.PrivacyPolicyUrl ?? systemSettings?.DefaultPrivacyPolicyUrl,
            SettingsVersion = settings?.SettingsVersion ?? 0,
            IsSafeMode = settings?.IsSafeMode ?? false,
        };
    }

    private static Identity.Domain.Entities.TenantSettings? GetEffectiveSettings(
        Identity.Domain.Entities.Tenant tenant
    )
    {
        // If tenant has own settings, use them
        if (tenant.Settings != null)
            return tenant.Settings;

        // Otherwise inherit from parent
        if (tenant.ParentTenant?.Settings != null)
            return tenant.ParentTenant.Settings;

        return null;
    }
}
