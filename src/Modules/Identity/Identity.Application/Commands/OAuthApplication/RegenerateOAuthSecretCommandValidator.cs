using FluentValidation;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Validator for RegenerateOAuthSecretCommandValidator.
/// </summary>
public sealed class RegenerateOAuthSecretCommandValidator : AbstractValidator<RegenerateOAuthSecretCommand>
{
    public RegenerateOAuthSecretCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
