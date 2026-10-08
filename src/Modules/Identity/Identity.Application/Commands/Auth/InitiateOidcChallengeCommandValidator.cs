using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for InitiateOidcChallengeCommand.
/// </summary>
public sealed class InitiateOidcChallengeCommandValidator : AbstractValidator<InitiateOidcChallengeCommand>
{
    public InitiateOidcChallengeCommandValidator()
    {
            RuleFor(v => v.ProviderId).NotEmpty();
            RuleFor(v => v.CallbackUrl).NotEmpty().MaximumLength(200);
    }
}
