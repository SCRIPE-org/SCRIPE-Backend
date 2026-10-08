using FluentValidation;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Validator for RemovePasskeyCommandValidator.
/// </summary>
public sealed class RemovePasskeyCommandValidator : AbstractValidator<RemovePasskeyCommand>
{
    public RemovePasskeyCommandValidator()
    {
            RuleFor(v => v.PasskeyId).NotEmpty();
        }
}
