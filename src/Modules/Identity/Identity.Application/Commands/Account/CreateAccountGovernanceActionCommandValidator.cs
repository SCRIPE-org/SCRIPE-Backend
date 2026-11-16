using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Validator for <see cref="CreateAccountGovernanceActionCommand"/>.
/// </summary>
public sealed class CreateAccountGovernanceActionCommandValidator
    : AbstractValidator<CreateAccountGovernanceActionCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="CreateAccountGovernanceActionCommand"/>.
    /// </summary>
    public CreateAccountGovernanceActionCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
        RuleFor(v => v.Payload.ActionType)
            .NotEmpty()
            .MaximumLength(32)
            .When(v => v.Payload is not null);
        RuleFor(v => v.Payload.Justification)
            .MaximumLength(500)
            .When(v => v.Payload is not null);
        RuleFor(v => v.Payload.EndsAtUtc)
            .GreaterThan(v => v.Payload.StartsAtUtc!.Value)
            .WithMessage("Delegation end timestamp must be after the start timestamp.")
            .When(v => v.Payload?.StartsAtUtc is not null && v.Payload?.EndsAtUtc is not null);
    }
}
