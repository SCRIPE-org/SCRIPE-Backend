using FluentValidation;
using Identity.Application.Validation;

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
        RuleFor(v => v.SlotConfigJson).MaximumLength(10000).When(v => v.SlotConfigJson != null);
        RuleFor(v => v.DraftBrandingJson)
            .MaximumLength(20000)
            .When(v => v.DraftBrandingJson != null);
        RuleFor(v => v.DefaultCompanyName)
            .MaximumLength(200)
            .Must(v => !BrandingJsonSanitizer.ContainsDangerousDisplayText(v, out _))
            .WithMessage("DefaultCompanyName contains prohibited markup or script content.")
            .When(v => v.DefaultCompanyName != null);
        RuleFor(v => v.DefaultLogoUrl).MaximumLength(500).When(v => v.DefaultLogoUrl != null);
        RuleFor(v => v.DefaultLogoUrl)
            .Must(TenantSettingsUrlRules.IsSafePublicUrl)
            .WithMessage("DefaultLogoUrl must be an https URL or a stored file path.")
            .When(v => !string.IsNullOrWhiteSpace(v.DefaultLogoUrl));
        RuleFor(v => v.DefaultFaviconUrl).MaximumLength(500).When(v => v.DefaultFaviconUrl != null);
        RuleFor(v => v.DefaultFaviconUrl)
            .Must(TenantSettingsUrlRules.IsSafePublicUrl)
            .WithMessage("DefaultFaviconUrl must be an https URL or a stored file path.")
            .When(v => !string.IsNullOrWhiteSpace(v.DefaultFaviconUrl));
        RuleFor(v => v.DefaultLoginHeadline)
            .MaximumLength(200)
            .Must(v => !BrandingJsonSanitizer.ContainsDangerousDisplayText(v, out _))
            .WithMessage("DefaultLoginHeadline contains prohibited markup or script content.")
            .When(v => v.DefaultLoginHeadline != null);
        RuleFor(v => v.DefaultLoginSubtitle)
            .MaximumLength(500)
            .Must(v => !BrandingJsonSanitizer.ContainsDangerousDisplayText(v, out _))
            .WithMessage("DefaultLoginSubtitle contains prohibited markup or script content.")
            .When(v => v.DefaultLoginSubtitle != null);
        RuleFor(v => v.DefaultPrimaryColor)
            .MaximumLength(20)
            .Matches(@"\A#[0-9a-fA-F]{6}\z")
            .WithMessage("DefaultPrimaryColor must be a valid hex color (#RRGGBB).")
            .When(v => !string.IsNullOrEmpty(v.DefaultPrimaryColor));
        RuleFor(v => v.DefaultSecondaryColor)
            .MaximumLength(20)
            .Matches(@"\A#[0-9a-fA-F]{6}\z")
            .WithMessage("DefaultSecondaryColor must be a valid hex color (#RRGGBB).")
            .When(v => !string.IsNullOrEmpty(v.DefaultSecondaryColor));
        RuleFor(v => v.DefaultTermsOfServiceUrl)
            .MaximumLength(500)
            .When(v => v.DefaultTermsOfServiceUrl != null);
        RuleFor(v => v.DefaultTermsOfServiceUrl)
            .Must(TenantSettingsUrlRules.IsSafePublicUrl)
            .WithMessage("DefaultTermsOfServiceUrl must be an https URL or a stored file path.")
            .When(v => !string.IsNullOrWhiteSpace(v.DefaultTermsOfServiceUrl));
        RuleFor(v => v.DefaultPrivacyPolicyUrl)
            .MaximumLength(500)
            .When(v => v.DefaultPrivacyPolicyUrl != null);
        RuleFor(v => v.DefaultPrivacyPolicyUrl)
            .Must(TenantSettingsUrlRules.IsSafePublicUrl)
            .WithMessage("DefaultPrivacyPolicyUrl must be an https URL or a stored file path.")
            .When(v => !string.IsNullOrWhiteSpace(v.DefaultPrivacyPolicyUrl));
        RuleFor(v => v.DashboardThemeJson)
            .MaximumLength(20000)
            .When(v => v.DashboardThemeJson != null);
        RuleFor(v => v.DraftDashboardThemeJson)
            .MaximumLength(20000)
            .When(v => v.DraftDashboardThemeJson != null);
    }
}
