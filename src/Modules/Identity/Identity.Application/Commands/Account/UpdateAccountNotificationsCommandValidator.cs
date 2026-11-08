using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Validator for <see cref="UpdateAccountNotificationsCommand"/>.
/// </summary>
public sealed class UpdateAccountNotificationsCommandValidator
    : AbstractValidator<UpdateAccountNotificationsCommand>
{
    public UpdateAccountNotificationsCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
    }
}
