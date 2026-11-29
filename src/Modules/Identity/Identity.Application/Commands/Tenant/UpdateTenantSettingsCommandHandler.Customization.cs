using Identity.Application.Validation;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Tenant;

public sealed partial class UpdateTenantSettingsCommandHandler
{
    private static void ApplyCustomizationSettings(
        UpdateTenantSettingsCommand request,
        TenantSettings settings
    )
    {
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
        if (request.TermsOfServiceUrl != null)
            settings.TermsOfServiceUrl = request.TermsOfServiceUrl;
        if (request.PrivacyPolicyUrl != null)
            settings.PrivacyPolicyUrl = request.PrivacyPolicyUrl;
        if (request.DraftDashboardThemeJson != null)
        {
            // Sanitised on write — the draft reaches a CSS sink once published.
            settings.DraftDashboardThemeJson = DashboardThemeJsonValidator.ValidateAndSanitize(
                request.DraftDashboardThemeJson,
                out _
            );
        }
    }
}
