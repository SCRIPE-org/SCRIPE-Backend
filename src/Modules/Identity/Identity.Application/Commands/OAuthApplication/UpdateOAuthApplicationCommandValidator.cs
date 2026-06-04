using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Validator for UpdateOAuthApplicationCommand.
/// Mirrors CreateOAuthApplicationCommandValidator rules for partial updates.
/// </summary>
public sealed class UpdateOAuthApplicationCommandValidator
    : AbstractValidator<UpdateOAuthApplicationCommand>
{
    public UpdateOAuthApplicationCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage(l["validation.required", new { field = "Id" }]);

        RuleFor(x => x.DisplayName).MaximumLength(200).When(x => x.DisplayName != null);

        RuleFor(x => x.AllowedScopes).MaximumLength(1000).When(x => x.AllowedScopes != null);

        RuleFor(x => x.AllowedGrantTypes).MaximumLength(500).When(x => x.AllowedGrantTypes != null);

        RuleFor(x => x.LogoUri).MaximumLength(500).When(x => x.LogoUri != null);

        RuleFor(x => x.Description).MaximumLength(1000).When(x => x.Description != null);

        RuleFor(x => x.AccessTokenLifetimeMinutes)
            .GreaterThan(0)
            .When(x => x.AccessTokenLifetimeMinutes.HasValue);

        RuleFor(x => x.RefreshTokenLifetimeDays)
            .GreaterThan(0)
            .When(x => x.RefreshTokenLifetimeDays.HasValue);
    }
}
