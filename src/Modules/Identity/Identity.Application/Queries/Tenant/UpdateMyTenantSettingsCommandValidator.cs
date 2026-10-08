using FluentValidation;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Validator for UpdateMyTenantSettingsCommand.
/// </summary>
public sealed class UpdateMyTenantSettingsCommandValidator : AbstractValidator<UpdateMyTenantSettingsCommand>
{
    public UpdateMyTenantSettingsCommandValidator()
    {
            RuleFor(v => v.LogoUrl).MaximumLength(200).When(v => v.LogoUrl != null);
            RuleFor(v => v.PrimaryColor).MaximumLength(200).When(v => v.PrimaryColor != null);
            RuleFor(v => v.CompanyName).MaximumLength(200).When(v => v.CompanyName != null);
            RuleFor(v => v.SecondaryColor).MaximumLength(200).When(v => v.SecondaryColor != null);
            RuleFor(v => v.FaviconUrl).MaximumLength(200).When(v => v.FaviconUrl != null);
            RuleFor(v => v.LoginHeadline).MaximumLength(200).When(v => v.LoginHeadline != null);
            RuleFor(v => v.LoginSubtitle).MaximumLength(200).When(v => v.LoginSubtitle != null);
            RuleFor(v => v.LoginBrandingJson).MaximumLength(200).When(v => v.LoginBrandingJson != null);
            RuleFor(v => v.DashboardThemeJson).MaximumLength(200).When(v => v.DashboardThemeJson != null);
            RuleFor(v => v.AllowedLayoutsJson).MaximumLength(200).When(v => v.AllowedLayoutsJson != null);
            RuleFor(v => v.AllowedAdminSettingsJson).MaximumLength(200).When(v => v.AllowedAdminSettingsJson != null);
            RuleFor(v => v.DraftBrandingJson).MaximumLength(200).When(v => v.DraftBrandingJson != null);
            RuleFor(v => v.LoginTextOverridesJson).MaximumLength(200).When(v => v.LoginTextOverridesJson != null);
            RuleFor(v => v.CustomFeaturesJson).MaximumLength(200).When(v => v.CustomFeaturesJson != null);
            RuleFor(v => v.SlotConfigJson).MaximumLength(200).When(v => v.SlotConfigJson != null);
            RuleFor(v => v.AuthPagesBrandingJson).MaximumLength(200).When(v => v.AuthPagesBrandingJson != null);
            RuleFor(v => v.DraftAuthPagesBrandingJson).MaximumLength(200).When(v => v.DraftAuthPagesBrandingJson != null);
            RuleFor(v => v.TermsOfServiceUrl).MaximumLength(200).When(v => v.TermsOfServiceUrl != null);
            RuleFor(v => v.PrivacyPolicyUrl).MaximumLength(200).When(v => v.PrivacyPolicyUrl != null);
            RuleFor(v => v.DraftDashboardThemeJson).MaximumLength(200).When(v => v.DraftDashboardThemeJson != null);
    }
}
