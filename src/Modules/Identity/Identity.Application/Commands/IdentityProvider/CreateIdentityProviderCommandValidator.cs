using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Validator for CreateIdentityProviderCommand
/// </summary>
public sealed class CreateIdentityProviderCommandValidator
    : AbstractValidator<CreateIdentityProviderCommand>
{
    public CreateIdentityProviderCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.name"] }])
            .MaximumLength(100);

        RuleFor(x => x.Slug)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.slug"] }])
            .MaximumLength(50)
            .Matches("^[a-z0-9-]+$")
            .WithMessage(l["validation.slugFormat"]);

        RuleFor(x => x.Protocol).MaximumLength(30);
        RuleFor(x => x.Authority).MaximumLength(500);
        RuleFor(x => x.ClientId).MaximumLength(200);
        RuleFor(x => x.ClientSecret).MaximumLength(500);
        RuleFor(x => x.Scopes).MaximumLength(1000);
        RuleFor(x => x.RedirectUri).MaximumLength(500);
        RuleFor(x => x.ClaimMappingJson).MaximumLength(2000);
        RuleFor(x => x.IconUrl).MaximumLength(500);
        RuleFor(x => x.ButtonColor).MaximumLength(50);
        RuleFor(x => x.ButtonLabel).MaximumLength(200);
    }
}
