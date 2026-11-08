using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Validator for <see cref="RevokeAccountDelegationCommand"/>.
/// </summary>
public sealed class RevokeAccountDelegationCommandValidator
    : AbstractValidator<RevokeAccountDelegationCommand>
{
    public RevokeAccountDelegationCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.EncryptedDelegationId).NotEmpty();
    }
}
