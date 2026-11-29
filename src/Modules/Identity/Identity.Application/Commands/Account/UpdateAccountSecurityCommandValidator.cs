using Core.Application.Idempotency;
using FluentValidation;
using Identity.Application.Behaviors;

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
        RuleForEach(v => v.Payload.AllowedCidrs)
            .Must(SovereignAccountSecurityEvaluator.IsValidCidrEntry)
            .WithMessage("Each allowlist entry must be a valid IPv4/IPv6 address or CIDR range.")
            .When(v => v.Payload?.AllowedCidrs is not null);
    }
}
