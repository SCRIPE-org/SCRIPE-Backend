using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Validator for <see cref="UpdateAccountSecurityCommand"/>.
/// </summary>
public sealed class UpdateAccountSecurityCommandValidator
    : AbstractValidator<UpdateAccountSecurityCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="UpdateAccountSecurityCommand"/>.
    /// </summary>
    public UpdateAccountSecurityCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
    }
}
