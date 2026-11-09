using FluentValidation;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Validator for RegenerateOAuthSecretCommand.
/// </summary>
public sealed class RegenerateOAuthSecretCommandValidator
    : AbstractValidator<RegenerateOAuthSecretCommand>
{
    public RegenerateOAuthSecretCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
