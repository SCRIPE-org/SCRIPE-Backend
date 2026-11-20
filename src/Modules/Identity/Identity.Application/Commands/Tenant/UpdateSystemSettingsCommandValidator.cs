using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for UpdateSystemSettingsCommand.
/// </summary>
public sealed class UpdateSystemSettingsCommandValidator
    : AbstractValidator<UpdateSystemSettingsCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateSystemSettingsCommandValidator"/> class.
    /// </summary>
    public UpdateSystemSettingsCommandValidator()
    {
        RuleFor(v => v.DefaultThemeJson).MaximumLength(20000).When(v => v.DefaultThemeJson != null);
        RuleFor(v => v.LayoutCatalogJson)
            .MaximumLength(20000)
            .When(v => v.LayoutCatalogJson != null);
        RuleFor(v => v.SlotRegistryJson).MaximumLength(20000).When(v => v.SlotRegistryJson != null);
        RuleFor(v => v.LoginBrandingJson)
            .MaximumLength(20000)
            .When(v => v.LoginBrandingJson != null);
        RuleFor(v => v.SlotConfigJson).MaximumLength(5000).When(v => v.SlotConfigJson != null);
        RuleFor(v => v.DraftBrandingJson)
            .MaximumLength(20000)
            .When(v => v.DraftBrandingJson != null);
        RuleFor(v => v.DefaultCompanyName)
            .MaximumLength(200)
            .When(v => v.DefaultCompanyName != null);
        RuleFor(v => v.DefaultLogoUrl).MaximumLength(500).When(v => v.DefaultLogoUrl != null);
        RuleFor(v => v.DefaultFaviconUrl).MaximumLength(500).When(v => v.DefaultFaviconUrl != null);
        RuleFor(v => v.DefaultLoginHeadline)
            .MaximumLength(200)
            .When(v => v.DefaultLoginHeadline != null);
        RuleFor(v => v.DefaultLoginSubtitle)
            .MaximumLength(500)
            .When(v => v.DefaultLoginSubtitle != null);
        RuleFor(v => v.DefaultPrimaryColor)
            .MaximumLength(20)
            .When(v => v.DefaultPrimaryColor != null);
        RuleFor(v => v.DefaultSecondaryColor)
            .MaximumLength(20)
            .When(v => v.DefaultSecondaryColor != null);
        RuleFor(v => v.DefaultTermsOfServiceUrl)
            .MaximumLength(500)
            .When(v => v.DefaultTermsOfServiceUrl != null);
        RuleFor(v => v.DefaultPrivacyPolicyUrl)
            .MaximumLength(500)
            .When(v => v.DefaultPrivacyPolicyUrl != null);
        RuleFor(v => v.DashboardThemeJson)
            .MaximumLength(20000)
            .When(v => v.DashboardThemeJson != null);
        RuleFor(v => v.DraftDashboardThemeJson)
            .MaximumLength(20000)
            .When(v => v.DraftDashboardThemeJson != null);
    }
}
