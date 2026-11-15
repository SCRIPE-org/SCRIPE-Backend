using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Validator for UpdateOAuthApplicationCommand.
/// </summary>
public sealed class UpdateOAuthApplicationCommandValidator
    : AbstractValidator<UpdateOAuthApplicationCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateOAuthApplicationCommandValidator"/> class.
    /// </summary>
    public UpdateOAuthApplicationCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.DisplayName).MaximumLength(200).When(v => v.DisplayName != null);
        RuleFor(v => v.Protocol).MaximumLength(200).When(v => v.Protocol != null);
        RuleFor(v => v.SamlAcsUrl).MaximumLength(200).When(v => v.SamlAcsUrl != null);
        RuleFor(v => v.SamlSpCertificate).MaximumLength(200).When(v => v.SamlSpCertificate != null);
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
