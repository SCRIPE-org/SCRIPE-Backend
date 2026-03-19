using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetMyTenantSettingsQuery - get settings for current user's tenant
/// Requires: tenant_settings.view permission
/// </summary>
public sealed class GetMyTenantSettingsQueryHandler
    : IQueryHandler<GetMyTenantSettingsQuery, TenantSettingsResponse>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public GetMyTenantSettingsQueryHandler(
        ITenantRepository tenantRepository,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<TenantSettingsResponse>> Handle(
        GetMyTenantSettingsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["tenant.noTenantSettingsForSysAdmin"]
            );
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

        return new TenantSettingsResponse
        {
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
            LogoUrl = settings?.LogoUrl,
            PrimaryColor = settings?.PrimaryColor,
            CompanyName = settings?.CompanyName,
            SecondaryColor = settings?.SecondaryColor,
            FaviconUrl = settings?.FaviconUrl,
            LoginHeadline = settings?.LoginHeadline,
            LoginSubtitle = settings?.LoginSubtitle,
            IdentityProviderMode = settings?.IdentityProviderMode ?? "inherit",
            // Customization system
            LoginBrandingJson = settings?.LoginBrandingJson,
            DashboardThemeJson = settings?.DashboardThemeJson,
            AllowedLayoutsJson = settings?.AllowedLayoutsJson,
            AllowAdminThemeOverride = settings?.AllowAdminThemeOverride ?? false,
            AllowedAdminSettingsJson = settings?.AllowedAdminSettingsJson,
            DraftBrandingJson = settings?.DraftBrandingJson,
            LoginTextOverridesJson = settings?.LoginTextOverridesJson,
            CustomFeaturesJson = settings?.CustomFeaturesJson,
            SlotConfigJson = settings?.SlotConfigJson,
            TermsOfServiceUrl = settings?.TermsOfServiceUrl,
            PrivacyPolicyUrl = settings?.PrivacyPolicyUrl,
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
