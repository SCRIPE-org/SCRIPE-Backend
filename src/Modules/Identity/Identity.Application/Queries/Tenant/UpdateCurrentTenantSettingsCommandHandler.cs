using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Validation;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for UpdateCurrentTenantSettingsCommand - update settings for current user's tenant
/// Requires: tenant_settings.update permission
/// </summary>
public sealed class UpdateCurrentTenantSettingsCommandHandler
    : IRequestHandler<UpdateCurrentTenantSettingsCommand, Result>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICustomizationRepository _customizationRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateCurrentTenantSettingsCommandHandler(
        ITenantRepository tenantRepository,
        ICustomizationRepository customizationRepo,
        ICurrentUser currentUser,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _customizationRepo = customizationRepo;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateCurrentTenantSettingsCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            // System admin → route saves to system settings
            return await HandleSystemSettingsUpdate(request, ct);
        }

        // Fetch tenant with settings
        var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ["Settings"], ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Create settings if none exist
        var settings =
            tenant.Settings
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
        if (request.PasswordRequireNumber.HasValue)
            settings.PasswordRequireNumber = request.PasswordRequireNumber.Value;
        if (request.PasswordRequireSpecial.HasValue)
            settings.PasswordRequireSpecial = request.PasswordRequireSpecial.Value;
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
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }

    /// <summary>
    /// System admin save: route to system settings instead of tenant settings.
    /// Maps request fields → SystemSettings default fields.
    /// </summary>
    private async Task<Result> HandleSystemSettingsUpdate(
        UpdateCurrentTenantSettingsCommand request,
        CancellationToken ct
    )
    {
        var sysSettings =
            await _customizationRepo.GetSystemSettingsAsync(ct)
            ?? new Identity.Domain.Entities.SystemSettings { Id = Guid.NewGuid() };

        // Map tenant branding fields → system default fields
        if (request.LogoUrl != null)
            sysSettings.DefaultLogoUrl = request.LogoUrl;
        if (request.PrimaryColor != null)
            sysSettings.DefaultPrimaryColor = request.PrimaryColor;
        if (request.CompanyName != null)
            sysSettings.DefaultCompanyName = request.CompanyName;
        if (request.SecondaryColor != null)
            sysSettings.DefaultSecondaryColor = request.SecondaryColor;
        if (request.FaviconUrl != null)
            sysSettings.DefaultFaviconUrl = request.FaviconUrl;
        if (request.LoginHeadline != null)
            sysSettings.DefaultLoginHeadline = request.LoginHeadline;
        if (request.LoginSubtitle != null)
            sysSettings.DefaultLoginSubtitle = request.LoginSubtitle;
        if (request.TermsOfServiceUrl != null)
            sysSettings.DefaultTermsOfServiceUrl = request.TermsOfServiceUrl;
        if (request.PrivacyPolicyUrl != null)
            sysSettings.DefaultPrivacyPolicyUrl = request.PrivacyPolicyUrl;

        // Customization system
        if (request.LoginBrandingJson != null)
            sysSettings.LoginBrandingJson = request.LoginBrandingJson;
        if (request.DraftBrandingJson != null)
            sysSettings.DraftBrandingJson = request.DraftBrandingJson;
        if (request.DashboardThemeJson != null)
        {
            sysSettings.DashboardThemeJson = DashboardThemeJsonValidator.ValidateAndSanitize(
                request.DashboardThemeJson,
                out _
            );
        }
        if (request.SlotConfigJson != null)
            sysSettings.SlotConfigJson = request.SlotConfigJson;
        if (request.DraftDashboardThemeJson != null)
        {
            // Same reasoning as the tenant branch above.
            sysSettings.DraftDashboardThemeJson = DashboardThemeJsonValidator.ValidateAndSanitize(
                request.DraftDashboardThemeJson,
                out _
            );
        }

        await _customizationRepo.UpsertSystemSettingsAsync(sysSettings, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
