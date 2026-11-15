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
        RuleFor(v => v.SamlAcsUrl).MaximumLength(200).When(v => v.SamlAcsUrl != null);
        RuleFor(v => v.SamlSpCertificate).MaximumLength(200).When(v => v.SamlSpCertificate != null);
        RuleFor(v => v.ClientType).MaximumLength(200).When(v => v.ClientType != null);
        RuleFor(v => v.RedirectUrisJson).MaximumLength(200).When(v => v.RedirectUrisJson != null);
        RuleFor(v => v.PostLogoutRedirectUrisJson)
            .MaximumLength(200)
            .When(v => v.PostLogoutRedirectUrisJson != null);
        RuleFor(v => v.AllowedScopes).MaximumLength(200).When(v => v.AllowedScopes != null);
        RuleFor(v => v.AllowedGrantTypes).MaximumLength(200).When(v => v.AllowedGrantTypes != null);
        RuleFor(v => v.LogoUri).MaximumLength(200).When(v => v.LogoUri != null);
        RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
    }
}
