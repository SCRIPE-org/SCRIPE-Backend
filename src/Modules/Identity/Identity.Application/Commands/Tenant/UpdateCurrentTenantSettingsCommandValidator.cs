using FluentValidation;
using Identity.Application.Validation;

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
        // Security-policy fields are rejected with 403 Identity.SecurityPolicyMutationForbidden
        // in the handler before any value validation so clients receive the dedicated policy redirect.
        When(
            v => !TenantSecurityPolicyMutationHelper.HasSecurityPolicyMutation(v),
            () =>
            {
                RuleFor(v => v.LogoUrl).MaximumLength(500).When(v => v.LogoUrl != null);
                RuleFor(v => v.PrimaryColor)
                    .MaximumLength(20)
                    .Matches(@"\A#[0-9a-fA-F]{6}\z")
                    .WithMessage("PrimaryColor must be a valid hex color (#RRGGBB).")
                    .When(v => !string.IsNullOrEmpty(v.PrimaryColor));
                RuleFor(v => v.CompanyName)
                    .MaximumLength(200)
                    .Must(v => !BrandingJsonSanitizer.ContainsDangerousDisplayText(v, out _))
                    .WithMessage("CompanyName contains prohibited markup or script content.")
                    .When(v => v.CompanyName != null);
                RuleFor(v => v.SecondaryColor)
                    .MaximumLength(20)
                    .Matches(@"\A#[0-9a-fA-F]{6}\z")
                    .WithMessage("SecondaryColor must be a valid hex color (#RRGGBB).")
                    .When(v => !string.IsNullOrEmpty(v.SecondaryColor));
                RuleFor(v => v.FaviconUrl).MaximumLength(500).When(v => v.FaviconUrl != null);
                RuleFor(v => v.LoginHeadline)
                    .MaximumLength(200)
                    .Must(v => !BrandingJsonSanitizer.ContainsDangerousDisplayText(v, out _))
                    .WithMessage("LoginHeadline contains prohibited markup or script content.")
                    .When(v => v.LoginHeadline != null);
                RuleFor(v => v.LoginSubtitle)
                    .MaximumLength(500)
                    .Must(v => !BrandingJsonSanitizer.ContainsDangerousDisplayText(v, out _))
                    .WithMessage("LoginSubtitle contains prohibited markup or script content.")
                    .When(v => v.LoginSubtitle != null);
                RuleFor(v => v.LoginBrandingJson)
                    .MaximumLength(20000)
                    .When(v => v.LoginBrandingJson != null);
                RuleFor(v => v.DashboardThemeJson)
                    .MaximumLength(20000)
                    .When(v => v.DashboardThemeJson != null);
                RuleFor(v => v.DefaultThemeMode)
                    .MaximumLength(16)
                    .Must(m =>
                        Identity.Application.Services.TenantDisplayDefaultsHelper.NormalizeThemeMode(
                            m
                        ) != null
                    )
                    .WithMessage("Invalid DefaultThemeMode. Allowed values: light, dark, system.")
                    .When(v => v.DefaultThemeMode != null);
                RuleFor(v => v.DefaultLanguage)
                    .MaximumLength(16)
                    .Must(l =>
                        Identity.Application.Services.TenantDisplayDefaultsHelper.NormalizeLanguage(
                            l
                        ) != null
                    )
                    .WithMessage("Invalid DefaultLanguage. Allowed values: en, ar.")
                    .When(v => v.DefaultLanguage != null);
                RuleFor(v => v.AllowedUserPreferencePathsJson)
                    .MaximumLength(5000)
                    .When(v => v.AllowedUserPreferencePathsJson != null);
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
                    .MaximumLength(10000)
                    .When(v => v.LoginTextOverridesJson != null);
                RuleFor(v => v.CustomFeaturesJson)
                    .MaximumLength(5000)
                    .When(v => v.CustomFeaturesJson != null);
                RuleFor(v => v.SlotConfigJson)
                    .MaximumLength(10000)
                    .When(v => v.SlotConfigJson != null);
                RuleFor(v => v.AuthPagesBrandingJson)
                    .MaximumLength(15000)
                    .When(v => v.AuthPagesBrandingJson != null);
                RuleFor(v => v.DraftAuthPagesBrandingJson)
                    .MaximumLength(15000)
                    .When(v => v.DraftAuthPagesBrandingJson != null);
                RuleFor(v => v.TermsOfServiceUrl)
                    .MaximumLength(500)
                    .When(v => v.TermsOfServiceUrl != null);
                RuleFor(v => v.PrivacyPolicyUrl)
                    .MaximumLength(500)
                    .When(v => v.PrivacyPolicyUrl != null);
                RuleFor(v => v.DraftDashboardThemeJson)
                    .MaximumLength(20000)
                    .When(v => v.DraftDashboardThemeJson != null);
                RuleFor(v => v.AuditRetentionDays)
                    .GreaterThanOrEqualTo(30)
                    .When(v => v.AuditRetentionDays.HasValue);
                RuleFor(v => v.LogoUrl)
                    .Must(TenantSettingsUrlRules.IsSafePublicUrl)
                    .WithMessage("LogoUrl must be an https URL or a stored file path.")
                    .When(v => !string.IsNullOrWhiteSpace(v.LogoUrl));
                RuleFor(v => v.FaviconUrl)
                    .Must(TenantSettingsUrlRules.IsSafePublicUrl)
                    .WithMessage("FaviconUrl must be an https URL or a stored file path.")
                    .When(v => !string.IsNullOrWhiteSpace(v.FaviconUrl));
                RuleFor(v => v.TermsOfServiceUrl)
                    .Must(TenantSettingsUrlRules.IsSafePublicUrl)
                    .WithMessage("TermsOfServiceUrl must be an https URL or a stored file path.")
                    .When(v => !string.IsNullOrWhiteSpace(v.TermsOfServiceUrl));
                RuleFor(v => v.PrivacyPolicyUrl)
                    .Must(TenantSettingsUrlRules.IsSafePublicUrl)
                    .WithMessage("PrivacyPolicyUrl must be an https URL or a stored file path.")
                    .When(v => !string.IsNullOrWhiteSpace(v.PrivacyPolicyUrl));
            }
        );
    }
}
