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

            // System admin → route saves to system settings
            return await HandleSystemSettingsUpdate(request, ct);
        }

        // Fetch tenant with settings
        var tenant = await _tenantRepository.GetByIdWithSettingsAsync(tenantId.Value, ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var existingRowVersion = tenant.Settings?.RowVersion ?? tenant.RowVersion;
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

        if (
            request.Require2FA == true
            && _featureChecker is not null
            && !await _featureChecker.IsEnabledAsync(tenantId.Value, "Identity.2FA.Enabled", ct)
        )
        {
            return Error.Validation(
                ErrorCodes.FeatureDisabled,
                _l["tenant.require2FaFeatureDisabled"]
            );
        }

        // Create settings if none exist
        var settings = tenant.Settings
            ?? new Identity.Domain.Entities.TenantSettings { TenantId = tenantId.Value };

        if (request.VenueOperatorScopeMode.HasValue)
            settings.VenueOperatorScopeMode = request.VenueOperatorScopeMode.Value;

        // Apply updates (only if value provided)
        if (request.MaxAdmins.HasValue)
            settings.MaxAdmins = request.MaxAdmins.Value;
        if (request.MaxRoles.HasValue)
            settings.MaxRoles = request.MaxRoles.Value;
        if (request.MaxSubTenants.HasValue)
            settings.MaxSubTenants = request.MaxSubTenants.Value;
        if (request.PasswordMinLength.HasValue)
            settings.PasswordMinLength = request.PasswordMinLength.Value;
        if (request.PasswordRequireUppercase.HasValue)
            settings.PasswordRequireUppercase = request.PasswordRequireUppercase.Value;
        if (request.PasswordRequireLowercase.HasValue)
            settings.PasswordRequireLowercase = request.PasswordRequireLowercase.Value;
        if (request.PasswordRequireNumber.HasValue)
            settings.PasswordRequireNumber = request.PasswordRequireNumber.Value;
        if (request.PasswordRequireSpecial.HasValue)
            settings.PasswordRequireSpecial = request.PasswordRequireSpecial.Value;
        if (request.PasswordHistoryCount.HasValue)
            settings.PasswordHistoryCount = request.PasswordHistoryCount.Value;
        if (request.CheckBreachedPasswords.HasValue)
            settings.CheckBreachedPasswords = request.CheckBreachedPasswords.Value;
        if (request.PasswordExpiryDays.HasValue)
            settings.PasswordExpiryDays = request.PasswordExpiryDays.Value;
        if (request.LoginLockoutThreshold.HasValue)
            settings.LoginLockoutThreshold = request.LoginLockoutThreshold.Value;
        if (request.LoginLockoutMinutes.HasValue)
            settings.LoginLockoutMinutes = request.LoginLockoutMinutes.Value;
        if (request.Require2FA.HasValue)
            settings.Require2FA = request.Require2FA.Value;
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
        if (request.IdentityProviderMode != null)
            settings.IdentityProviderMode = request.IdentityProviderMode;

        if (request.AuthenticationMode == Identity.Domain.Enums.TenantAuthenticationMode.SsoOnly)
        {
            var effectiveIdpMode = request.IdentityProviderMode
                ?? settings.IdentityProviderMode
                ?? "inherit";
            var hasActiveAdminSso = false;
            var hasActiveUserSso = false;
            if (_identityProviderRepository is not null)
            {
                var adminProviders = await _identityProviderRepository.GetEnabledForAdminsAsync(
                    tenantId.Value,
                    effectiveIdpMode,
                    ct
                );
                var userProviders = await _identityProviderRepository.GetEnabledForUsersAsync(
                    tenantId.Value,
                    effectiveIdpMode,
                    ct
                );
                hasActiveAdminSso = adminProviders.Any(p => p.EnabledForAdmins && !p.IsDeleted);
                hasActiveUserSso = userProviders.Any(p => p.EnabledForUsers && !p.IsDeleted);
            }

            if (!hasActiveAdminSso && !hasActiveUserSso)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "At least one active SSO identity provider must be configured and enabled before enforcing SsoOnly authentication."
                );
            }
        }

        if (request.AuthenticationMode.HasValue)
            settings.AuthenticationMode = request.AuthenticationMode.Value;
        if (request.AllowOwnerBreakGlassLocalLogin.HasValue)
            settings.AllowOwnerBreakGlassLocalLogin = request.AllowOwnerBreakGlassLocalLogin.Value;

        // Customization system
        if (request.LoginBrandingJson != null)
            settings.LoginBrandingJson = request.LoginBrandingJson;
        if (request.DashboardThemeJson != null)
        {
            settings.DashboardThemeJson = DashboardThemeJsonValidator.ValidateAndSanitize(
                request.DashboardThemeJson,
                out _
            );
        }
        if (request.AllowedLayoutsJson != null)
            settings.AllowedLayoutsJson = request.AllowedLayoutsJson;
        if (request.AllowAdminThemeOverride.HasValue)
            settings.AllowAdminThemeOverride = request.AllowAdminThemeOverride.Value;
        if (request.AllowedAdminSettingsJson != null)
            settings.AllowedAdminSettingsJson = request.AllowedAdminSettingsJson;
        if (request.DraftBrandingJson != null)
            settings.DraftBrandingJson = request.DraftBrandingJson;
        if (request.LoginTextOverridesJson != null)
            settings.LoginTextOverridesJson = request.LoginTextOverridesJson;
        if (request.CustomFeaturesJson != null)
            settings.CustomFeaturesJson = request.CustomFeaturesJson;
        if (request.SlotConfigJson != null)
            settings.SlotConfigJson = request.SlotConfigJson;
        if (request.AuthPagesBrandingJson != null)
            settings.AuthPagesBrandingJson = request.AuthPagesBrandingJson;
        if (request.DraftAuthPagesBrandingJson != null)
            settings.DraftAuthPagesBrandingJson = request.DraftAuthPagesBrandingJson;
        if (request.TermsOfServiceUrl != null)
            settings.TermsOfServiceUrl = request.TermsOfServiceUrl;
        if (request.PrivacyPolicyUrl != null)
            settings.PrivacyPolicyUrl = request.PrivacyPolicyUrl;
        if (request.DraftDashboardThemeJson != null)
        {
            // The draft is sanitised on the way in, not only on publish: it is
            // copied verbatim into the live DashboardThemeJson later, and the
            // frontend writes those values straight into CSS custom properties
            // and data-* attributes (dom-applicator.ts), which is a styling sink.
            settings.DraftDashboardThemeJson = DashboardThemeJsonValidator.ValidateAndSanitize(
                request.DraftDashboardThemeJson,
                out _
            );
        }

        tenant.Settings = settings;
        _tenantRepository.Update(tenant);
        settings.AdvanceRowVersion();
        tenant.AdvanceRowVersion();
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
