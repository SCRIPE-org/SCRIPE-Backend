using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for InitiateOidcChallengeCommandValidator.
/// </summary>
public sealed class InitiateOidcChallengeCommandValidator : AbstractValidator<InitiateOidcChallengeCommand>
{
    public InitiateOidcChallengeCommandValidator()
    {
            RuleFor(v => v.ProviderId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.CallbackUrl).NotEmpty().MaximumLength(200);
        }
}
