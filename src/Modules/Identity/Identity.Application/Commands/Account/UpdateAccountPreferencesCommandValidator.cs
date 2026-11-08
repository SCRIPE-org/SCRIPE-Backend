using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Validator for <see cref="UpdateAccountPreferencesCommand"/>.
/// </summary>
public sealed class UpdateAccountPreferencesCommandValidator
    : AbstractValidator<UpdateAccountPreferencesCommand>
{
    public UpdateAccountPreferencesCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
    }
}
