using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Validator for CreateOAuthApplicationCommand
/// </summary>
public sealed class CreateOAuthApplicationCommandValidator
    : AbstractValidator<CreateOAuthApplicationCommand>
{
    public CreateOAuthApplicationCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.DisplayName)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.displayName"] }])
            .MaximumLength(200);

        RuleFor(x => x.ClientType)
            .Must(t => t == null || t == "confidential" || t == "public")
            .WithMessage(l["validation.invalidClientType"]);

        RuleFor(x => x.AllowedScopes).MaximumLength(1000);
        RuleFor(x => x.AllowedGrantTypes).MaximumLength(500);
        RuleFor(x => x.LogoUri).MaximumLength(500);
        RuleFor(x => x.Description).MaximumLength(1000);

        RuleFor(x => x.AccessTokenLifetimeMinutes)
            .GreaterThan(0)
            .When(x => x.AccessTokenLifetimeMinutes.HasValue);

        RuleFor(x => x.RefreshTokenLifetimeDays)
            .GreaterThan(0)
            .When(x => x.RefreshTokenLifetimeDays.HasValue);
    }
}
