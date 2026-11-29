using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Validator for RemovePasskeyCommand.
/// </summary>
public sealed class RemovePasskeyCommandValidator : AbstractValidator<RemovePasskeyCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RemovePasskeyCommandValidator"/> class.
    /// </summary>
    public RemovePasskeyCommandValidator()
    {
        RuleFor(v => v.PasskeyId).NotEmpty().MaximumLength(256);
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
