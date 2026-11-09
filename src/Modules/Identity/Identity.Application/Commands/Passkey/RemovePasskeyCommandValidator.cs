using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Validator for RemovePasskeyCommand.
/// </summary>
public sealed class RemovePasskeyCommandValidator : AbstractValidator<RemovePasskeyCommand>
{
    public RemovePasskeyCommandValidator()
    {
        RuleFor(v => v.PasskeyId).NotEmpty();
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
