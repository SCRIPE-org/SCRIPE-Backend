using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Validator for <see cref="SendTestAccountNotificationCommand"/>.
/// </summary>
public sealed class SendTestAccountNotificationCommandValidator
    : AbstractValidator<SendTestAccountNotificationCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="SendTestAccountNotificationCommand"/>.
    /// </summary>
    public SendTestAccountNotificationCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Category).MaximumLength(32);
    }
}
