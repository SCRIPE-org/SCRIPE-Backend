using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for UpdateCurrentTenantSettingsCommand.
/// </summary>
public sealed class UpdateCurrentTenantSettingsCommandValidator
    : AbstractValidator<UpdateCurrentTenantSettingsCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateCurrentTenantSettingsCommandValidator"/> class.
    /// </summary>
    public UpdateCurrentTenantSettingsCommandValidator()
    {
        RuleFor(v => v.LogoUrl).MaximumLength(200).When(v => v.LogoUrl != null);
        RuleFor(v => v.PrimaryColor).MaximumLength(200).When(v => v.PrimaryColor != null);
        RuleFor(v => v.CompanyName).MaximumLength(200).When(v => v.CompanyName != null);
        RuleFor(v => v.SecondaryColor).MaximumLength(200).When(v => v.SecondaryColor != null);
        RuleFor(v => v.FaviconUrl).MaximumLength(200).When(v => v.FaviconUrl != null);
        RuleFor(v => v.LoginHeadline).MaximumLength(200).When(v => v.LoginHeadline != null);
        RuleFor(v => v.LoginSubtitle).MaximumLength(200).When(v => v.LoginSubtitle != null);
        RuleFor(v => v.LoginBrandingJson)
            .MaximumLength(20000)
            .When(v => v.LoginBrandingJson != null);
        RuleFor(v => v.DashboardThemeJson)
            .MaximumLength(20000)
            .When(v => v.DashboardThemeJson != null);
        RuleFor(v => v.AllowedLayoutsJson)
            .MaximumLength(5000)
            .When(v => v.AllowedLayoutsJson != null);
        RuleFor(v => v.AllowedAdminSettingsJson)
            .MaximumLength(5000)
            .When(v => v.AllowedAdminSettingsJson != null);
        RuleFor(v => v.DraftBrandingJson)
            .MaximumLength(20000)
            .When(v => v.DraftBrandingJson != null);
        RuleFor(v => v.LoginTextOverridesJson)
            .MaximumLength(5000)
            .When(v => v.LoginTextOverridesJson != null);
        RuleFor(v => v.CustomFeaturesJson)
            .MaximumLength(5000)
            .When(v => v.CustomFeaturesJson != null);
        RuleFor(v => v.SlotConfigJson).MaximumLength(5000).When(v => v.SlotConfigJson != null);
        RuleFor(v => v.AuthPagesBrandingJson)
            .MaximumLength(20000)
            .When(v => v.AuthPagesBrandingJson != null);
        RuleFor(v => v.DraftAuthPagesBrandingJson)
            .MaximumLength(20000)
            .When(v => v.DraftAuthPagesBrandingJson != null);
        RuleFor(v => v.TermsOfServiceUrl).MaximumLength(500).When(v => v.TermsOfServiceUrl != null);
        RuleFor(v => v.PrivacyPolicyUrl).MaximumLength(500).When(v => v.PrivacyPolicyUrl != null);
        RuleFor(v => v.DraftDashboardThemeJson)
            .MaximumLength(20000)
            .When(v => v.DraftDashboardThemeJson != null);
    }
}
