using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Validator for RenamePasskeyCommand.
/// </summary>
public sealed class RenamePasskeyCommandValidator : AbstractValidator<RenamePasskeyCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RenamePasskeyCommandValidator"/> class.
    /// </summary>
    public RenamePasskeyCommandValidator()
    {
        RuleFor(v => v.PasskeyId).NotEmpty().MaximumLength(256);
        RuleFor(v => v.NewName).NotEmpty().MaximumLength(200);
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
