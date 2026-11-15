using FluentValidation;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Validator for RegenerateOAuthSecretCommand.
/// </summary>
public sealed class RegenerateOAuthSecretCommandValidator
    : AbstractValidator<RegenerateOAuthSecretCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RegenerateOAuthSecretCommandValidator"/> class.
    /// </summary>
    public RegenerateOAuthSecretCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
