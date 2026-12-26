using Core.Application.Common;
using Identity.Application.Validation;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Branding and customization field validation partial for <see cref="UpdateTenantSettingsCommandHandler"/>.
/// </summary>
public sealed partial class UpdateTenantSettingsCommandHandler
{
    private static Error? ApplyCustomizationSettings(
        UpdateTenantSettingsCommand request,
        TenantSettings settings
    ) =>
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
            authPagesBrandingJson: null,
            draftAuthPagesBrandingJson: null,
            request.TermsOfServiceUrl,
            request.PrivacyPolicyUrl,
            request.DefaultThemeMode,
            request.DefaultLanguage,
            request.DefaultSidebarCollapsed,
            request.AllowUserPreferenceOverride,
            request.AllowedUserPreferencePathsJson
        );
}
