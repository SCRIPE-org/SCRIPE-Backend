using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Validator for CreateOAuthApplicationCommand.
/// </summary>
public sealed class CreateOAuthApplicationCommandValidator
    : AbstractValidator<CreateOAuthApplicationCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CreateOAuthApplicationCommandValidator"/> class.
    /// </summary>
    public CreateOAuthApplicationCommandValidator()
    {
        RuleFor(v => v.DisplayName).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Protocol).MaximumLength(200).When(v => v.Protocol != null);
        RuleFor(v => v.SamlAcsUrl)
            .MaximumLength(500)
            .Must(u => OAuthApplicationValidationHelper.IsAllowedWebSchemeUri(u, allowHttp: true))
            .WithMessage("SamlAcsUrl must be a valid http or https URL.")
            .When(v => !string.IsNullOrWhiteSpace(v.SamlAcsUrl));
        RuleFor(v => v.SamlSpCertificate).MaximumLength(200).When(v => v.SamlSpCertificate != null);
        RuleFor(v => v.ClientType).MaximumLength(200).When(v => v.ClientType != null);
        RuleFor(v => v.RedirectUrisJson)
            .MaximumLength(2000)
            .Must(j => OAuthApplicationValidationHelper.AreValidUriArrayJson(j, allowHttp: true))
            .WithMessage("RedirectUrisJson must be a JSON array of valid http or https URLs.")
            .When(v => v.RedirectUrisJson != null);
        RuleFor(v => v.PostLogoutRedirectUrisJson)
            .MaximumLength(2000)
            .Must(j => OAuthApplicationValidationHelper.AreValidUriArrayJson(j, allowHttp: true))
            .WithMessage(
                "PostLogoutRedirectUrisJson must be a JSON array of valid http or https URLs."
            )
            .When(v => v.PostLogoutRedirectUrisJson != null);
        RuleFor(v => v.AllowedScopes).MaximumLength(200).When(v => v.AllowedScopes != null);
        RuleFor(v => v.AllowedGrantTypes).MaximumLength(200).When(v => v.AllowedGrantTypes != null);
        RuleFor(v => v.LogoUri)
            .MaximumLength(500)
            .Must(u => OAuthApplicationValidationHelper.IsAllowedWebSchemeUri(u, allowHttp: true))
            .WithMessage("LogoUri must be a valid http or https URL.")
            .When(v => !string.IsNullOrWhiteSpace(v.LogoUri));
        RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
    }
}
