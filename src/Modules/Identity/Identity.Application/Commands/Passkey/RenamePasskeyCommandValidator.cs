using FluentValidation;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Validator for RenamePasskeyCommandValidator.
/// </summary>
public sealed class RenamePasskeyCommandValidator : AbstractValidator<RenamePasskeyCommand>
{
    public RenamePasskeyCommandValidator()
    {
            RuleFor(v => v.PasskeyId).NotEmpty();
            RuleFor(v => v.NewName).NotEmpty().MaximumLength(200);
        }
}
