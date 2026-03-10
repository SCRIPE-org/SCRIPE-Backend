using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Validator for UpdateIdentityProviderCommand
/// </summary>
public sealed class UpdateIdentityProviderCommandValidator
    : AbstractValidator<UpdateIdentityProviderCommand>
{
    public UpdateIdentityProviderCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage(l["validation.required", new { field = "Id" }]);

        RuleFor(x => x.Name).MaximumLength(100).When(x => x.Name != null);

        RuleFor(x => x.Slug)
            .MaximumLength(50)
            .Matches("^[a-z0-9-]+$")
            .WithMessage(l["validation.slugFormat"])
            .When(x => x.Slug != null);

        RuleFor(x => x.Protocol).MaximumLength(30).When(x => x.Protocol != null);
        RuleFor(x => x.Authority).MaximumLength(500).When(x => x.Authority != null);
        RuleFor(x => x.ClientId).MaximumLength(200).When(x => x.ClientId != null);
        RuleFor(x => x.ClientSecret).MaximumLength(500).When(x => x.ClientSecret != null);
        RuleFor(x => x.Scopes).MaximumLength(1000).When(x => x.Scopes != null);
        RuleFor(x => x.RedirectUri).MaximumLength(500).When(x => x.RedirectUri != null);
        RuleFor(x => x.ClaimMappingJson).MaximumLength(2000).When(x => x.ClaimMappingJson != null);
        RuleFor(x => x.IconUrl).MaximumLength(500).When(x => x.IconUrl != null);
        RuleFor(x => x.ButtonColor).MaximumLength(50).When(x => x.ButtonColor != null);
        RuleFor(x => x.ButtonLabel).MaximumLength(200).When(x => x.ButtonLabel != null);
    }
}
