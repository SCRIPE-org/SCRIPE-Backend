using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Validator for RenamePasskeyCommand.
/// </summary>
public sealed class RenamePasskeyCommandValidator : AbstractValidator<RenamePasskeyCommand>
{
    public RenamePasskeyCommandValidator()
    {
        RuleFor(v => v.PasskeyId).NotEmpty();
        RuleFor(v => v.NewName).NotEmpty().MaximumLength(200);
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
