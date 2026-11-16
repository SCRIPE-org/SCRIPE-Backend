using Core.Application.Idempotency;
using FluentValidation;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Validator for <see cref="UpdatePersonalAccessTokenCommand"/>.
/// </summary>
public sealed class UpdatePersonalAccessTokenCommandValidator
    : AbstractValidator<UpdatePersonalAccessTokenCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="UpdatePersonalAccessTokenCommand"/>.
    /// </summary>
    public UpdatePersonalAccessTokenCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.EncryptedPatId).NotEmpty();
        RuleFor(v => v.Payload).NotNull();
        RuleFor(v => v.Payload.Name).NotEmpty().MaximumLength(120).When(v => v.Payload is not null);
        RuleFor(v => v.Payload.Description)
            .MaximumLength(500)
            .When(v => v.Payload is not null && v.Payload.Description is not null);
        RuleFor(v => v.Payload.ExpiresInDays!.Value)
            .InclusiveBetween(1, 365)
            .When(v => v.Payload?.ExpiresInDays is not null);
        RuleForEach(v => v.Payload.AllowedCidrs!)
            .Must(SovereignAccountSecurityEvaluator.IsValidCidrEntry)
            .WithMessage("Invalid CIDR allowlist entry.")
            .When(v => v.Payload?.AllowedCidrs is not null);
    }
}
