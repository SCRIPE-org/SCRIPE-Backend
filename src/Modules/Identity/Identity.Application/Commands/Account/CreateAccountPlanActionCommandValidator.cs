using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Validator for <see cref="CreateAccountPlanActionCommand"/>.
/// </summary>
public sealed class CreateAccountPlanActionCommandValidator
    : AbstractValidator<CreateAccountPlanActionCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="CreateAccountPlanActionCommand"/>.
    /// </summary>
    public CreateAccountPlanActionCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
        RuleFor(v => v.Payload.ActionType)
            .NotEmpty()
            .MaximumLength(64)
            .When(v => v.Payload is not null);
    }
}
