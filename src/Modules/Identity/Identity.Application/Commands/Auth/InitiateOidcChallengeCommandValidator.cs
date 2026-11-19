using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for InitiateOidcChallengeCommand.
/// </summary>
public sealed class InitiateOidcChallengeCommandValidator
    : AbstractValidator<InitiateOidcChallengeCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="InitiateOidcChallengeCommandValidator"/> class.
    /// </summary>
    public InitiateOidcChallengeCommandValidator()
    {
        RuleFor(v => v.ProviderId).NotEmpty();
        RuleFor(v => v.CallbackUrl).NotEmpty().MaximumLength(2000);
    }
}
