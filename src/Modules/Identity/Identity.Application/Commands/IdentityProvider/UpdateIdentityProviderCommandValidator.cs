using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Validator for UpdateIdentityProviderCommand.
/// </summary>
public sealed class UpdateIdentityProviderCommandValidator
    : AbstractValidator<UpdateIdentityProviderCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateIdentityProviderCommandValidator"/> class.
    /// </summary>
    public UpdateIdentityProviderCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.Name).MaximumLength(200).When(v => v.Name != null);
        RuleFor(v => v.Slug).MaximumLength(200).When(v => v.Slug != null);
        RuleFor(v => v.Protocol).MaximumLength(200).When(v => v.Protocol != null);
        RuleFor(v => v.Authority).MaximumLength(200).When(v => v.Authority != null);
        RuleFor(v => v.AuthorizationEndpoint)
            .MaximumLength(200)
            .When(v => v.AuthorizationEndpoint != null);
        RuleFor(v => v.TokenEndpoint).MaximumLength(200).When(v => v.TokenEndpoint != null);
        RuleFor(v => v.UserInformationEndpoint)
            .MaximumLength(200)
            .When(v => v.UserInformationEndpoint != null);
        RuleFor(v => v.ClientSecret).MaximumLength(200).When(v => v.ClientSecret != null);
        RuleFor(v => v.Scopes).MaximumLength(200).When(v => v.Scopes != null);
        RuleFor(v => v.RedirectUri).MaximumLength(200).When(v => v.RedirectUri != null);
        RuleFor(v => v.SamlSsoUrl).MaximumLength(200).When(v => v.SamlSsoUrl != null);
        RuleFor(v => v.SamlCertificate).MaximumLength(200).When(v => v.SamlCertificate != null);
        RuleFor(v => v.ClaimMappingJson).MaximumLength(200).When(v => v.ClaimMappingJson != null);
        RuleFor(v => v.IconUrl).MaximumLength(200).When(v => v.IconUrl != null);
        RuleFor(v => v.ButtonColor).MaximumLength(200).When(v => v.ButtonColor != null);
        RuleFor(v => v.ButtonLabel).MaximumLength(200).When(v => v.ButtonLabel != null);
    }
}
