using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Application.Validation;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Handler for UpdateCurrentTenantSettingsCommand - update settings for current user's tenant
/// Requires: tenant_settings.update permission
/// </summary>
public sealed partial class UpdateCurrentTenantSettingsCommandHandler
    : IRequestHandler<UpdateCurrentTenantSettingsCommand, Result>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICustomizationRepository _customizationRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IIdentityProviderRepository? _identityProviderRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateCurrentTenantSettingsCommandHandler"/>.
    /// </summary>
    public UpdateCurrentTenantSettingsCommandHandler(
        ITenantRepository tenantRepository,
        ICustomizationRepository customizationRepo,
        ICurrentUser currentUser,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer,
        IFeatureChecker? featureChecker = null,
        IIdentityProviderRepository? identityProviderRepository = null
    )
    {
        _tenantRepository = tenantRepository;
        _customizationRepo = customizationRepo;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _featureChecker = featureChecker;
        _identityProviderRepository = identityProviderRepository;
    }

    /// <summary>
    /// Updates configuration and branding settings for the current administrator's tenant or system defaults.
    /// </summary>
    public async Task<Result> Handle(
        UpdateCurrentTenantSettingsCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                "Tenant or system customization settings cannot be modified while impersonating another administrator."
            );
        }

        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            if (
                _currentUser.ContextTenantId.HasValue
                || !AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser)
                || !AccountScopePolicyHelper.HasPermission(_currentUser, "system_settings.update")
            )
            {
                return AccountScopePolicyHelper.Forbidden(_l);
            }

            if (TenantSecurityPolicyMutationHelper.HasSecurityPolicyMutation(request))
            {
                return Error.Forbidden(
                    "Identity.SecurityPolicyMutationForbidden",
                    "Security policy settings cannot be modified through branding/customization settings. Use the dedicated security policy endpoint (requires tenant_security_policy.update)."
                );
            }

            // System admin → route saves to system settings
            return await HandleSystemSettingsUpdate(request, ct);
        }

        if (TenantSecurityPolicyMutationHelper.HasSecurityPolicyMutation(request))
        {
            return Error.Forbidden(
                "Identity.SecurityPolicyMutationForbidden",
                "Security policy settings cannot be modified through branding/customization settings. Use the dedicated security policy endpoint (requires tenant_security_policy.update)."
            );
        }

        // Fetch tenant with settings
        var tenant = await _tenantRepository.GetByIdWithSettingsAsync(tenantId.Value, ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var existingRowVersion = tenant.Settings is not null
            ? tenant.Settings.RowVersion
            : tenant.RowVersion;
        if (
            request.RowVersion is { Length: > 0 }
            && existingRowVersion is { Length: > 0 }
            && !existingRowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The tenant settings were modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        // Quota / audit controls are platform-owned: a tenant may not change its own.
        if (
            TenantSettingsSelfEditGuard.ChangesPlatformOwnedFields(
                tenant.Settings,
                request.MaxAdmins,
                request.MaxRoles,
                request.MaxSubTenants,
                request.AuditEnabled,
                request.AuditRetentionDays
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Quota and audit settings can only be changed by a platform administrator or a parent tenant."
            );
        }

        // Create settings if none exist
        var settings = tenant.Settings
            ?? new Identity.Domain.Entities.TenantSettings { TenantId = tenantId.Value };

        if (request.MaxAdmins.HasValue)
            settings.MaxAdmins = request.MaxAdmins.Value;
        if (request.MaxRoles.HasValue)
            settings.MaxRoles = request.MaxRoles.Value;
        if (request.MaxSubTenants.HasValue)
            settings.MaxSubTenants = request.MaxSubTenants.Value;
        if (request.AuditRetentionDays.HasValue)
            settings.AuditRetentionDays = request.AuditRetentionDays.Value;
        if (request.AuditEnabled.HasValue)
            settings.AuditEnabled = request.AuditEnabled.Value;
        if (request.LogoUrl != null)
            settings.LogoUrl = request.LogoUrl;
        if (request.PrimaryColor != null)
            settings.PrimaryColor = request.PrimaryColor;
        if (request.CompanyName != null)
            settings.CompanyName = request.CompanyName;
        if (request.SecondaryColor != null)
            settings.SecondaryColor = request.SecondaryColor;
        if (request.FaviconUrl != null)
            settings.FaviconUrl = request.FaviconUrl;
        if (request.LoginHeadline != null)
            settings.LoginHeadline = request.LoginHeadline;
        if (request.LoginSubtitle != null)
            settings.LoginSubtitle = request.LoginSubtitle;

        if (
            BrandingJsonSanitizer.ValidateAndApplyTenantCustomizationFields(
                settings,
                request.LoginBrandingJson,
                request.DashboardThemeJson,
                request.AllowedLayoutsJson,
                request.AllowAdminThemeOverride,
                request.AllowedAdminSettingsJson,
                request.DraftBrandingJson,
                request.DraftDashboardThemeJson,
                request.LoginTextOverridesJson,
                request.CustomFeaturesJson,
                request.SlotConfigJson,
                request.AuthPagesBrandingJson,
                request.DraftAuthPagesBrandingJson,
                request.TermsOfServiceUrl,
                request.PrivacyPolicyUrl,
                request.DefaultThemeMode,
                request.DefaultLanguage,
                request.DefaultSidebarCollapsed,
                request.AllowUserPreferenceOverride,
                request.AllowedUserPreferencePathsJson
            ) is
            { } brandingErr
        )
        {
            return brandingErr;
        }

        tenant.Settings = settings;
        settings.AdvanceRowVersion();
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The tenant settings were modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        return Result.Success();
    }
}
