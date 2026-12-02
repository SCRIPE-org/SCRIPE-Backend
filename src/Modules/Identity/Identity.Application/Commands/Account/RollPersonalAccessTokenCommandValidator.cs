using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Validator for <see cref="RollPersonalAccessTokenCommand"/>.
/// </summary>
public sealed class RollPersonalAccessTokenCommandValidator
    : AbstractValidator<RollPersonalAccessTokenCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="RollPersonalAccessTokenCommand"/>.
    /// </summary>
    public RollPersonalAccessTokenCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.EncryptedPatId).NotEmpty().MaximumLength(256);
    }
}
