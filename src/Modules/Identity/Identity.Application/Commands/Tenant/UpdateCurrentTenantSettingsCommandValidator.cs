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
        RuleFor(v => v.LogoUrl).MaximumLength(500).When(v => v.LogoUrl != null);
        RuleFor(v => v.PrimaryColor)
            .MaximumLength(20)
            .Matches(@"^#[0-9a-fA-F]{6}$")
            .WithMessage("PrimaryColor must be a valid hex color (#RRGGBB).")
            .When(v => !string.IsNullOrEmpty(v.PrimaryColor));
        RuleFor(v => v.CompanyName).MaximumLength(200).When(v => v.CompanyName != null);
        RuleFor(v => v.SecondaryColor)
            .MaximumLength(20)
            .Matches(@"^#[0-9a-fA-F]{6}$")
            .WithMessage("SecondaryColor must be a valid hex color (#RRGGBB).")
            .When(v => !string.IsNullOrEmpty(v.SecondaryColor));
        RuleFor(v => v.FaviconUrl).MaximumLength(500).When(v => v.FaviconUrl != null);
        RuleFor(v => v.LoginHeadline).MaximumLength(200).When(v => v.LoginHeadline != null);
        RuleFor(v => v.LoginSubtitle).MaximumLength(500).When(v => v.LoginSubtitle != null);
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
            .MaximumLength(10000)
            .When(v => v.LoginTextOverridesJson != null);
        RuleFor(v => v.CustomFeaturesJson)
            .MaximumLength(5000)
            .When(v => v.CustomFeaturesJson != null);
        RuleFor(v => v.SlotConfigJson).MaximumLength(10000).When(v => v.SlotConfigJson != null);
        RuleFor(v => v.AuthPagesBrandingJson)
            .MaximumLength(15000)
            .When(v => v.AuthPagesBrandingJson != null);
        RuleFor(v => v.DraftAuthPagesBrandingJson)
            .MaximumLength(15000)
            .When(v => v.DraftAuthPagesBrandingJson != null);
        RuleFor(v => v.TermsOfServiceUrl).MaximumLength(500).When(v => v.TermsOfServiceUrl != null);
        RuleFor(v => v.PrivacyPolicyUrl).MaximumLength(500).When(v => v.PrivacyPolicyUrl != null);
        RuleFor(v => v.DraftDashboardThemeJson)
            .MaximumLength(20000)
            .When(v => v.DraftDashboardThemeJson != null);

        // SEC-07: bounds on security-critical policy values and safe public-page URLs.
        RuleFor(v => v.IdentityProviderMode)
            .Must(m => m is null || m is "inherit" or "custom")
            .WithMessage("IdentityProviderMode must be 'inherit' or 'custom'.");
        RuleFor(v => v.AuthenticationMode).IsInEnum().When(v => v.AuthenticationMode.HasValue);
        RuleFor(v => v.PasswordMinLength)
            .InclusiveBetween(8, 128)
            .When(v => v.PasswordMinLength.HasValue);
        RuleFor(v => v.PasswordHistoryCount)
            .InclusiveBetween(0, 24)
            .When(v => v.PasswordHistoryCount.HasValue);
        RuleFor(v => v.PasswordExpiryDays)
            .InclusiveBetween(0, 3650)
            .When(v => v.PasswordExpiryDays.HasValue);
        RuleFor(v => v.LoginLockoutThreshold)
            .InclusiveBetween(3, 20)
            .When(v => v.LoginLockoutThreshold.HasValue);
        RuleFor(v => v.LoginLockoutMinutes)
            .InclusiveBetween(1, 1440)
            .When(v => v.LoginLockoutMinutes.HasValue);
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
}
