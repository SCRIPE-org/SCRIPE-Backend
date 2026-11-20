using Core.Application.Idempotency;
using FluentValidation;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Validator for <see cref="CreateAccountIntegrationItemCommand"/>.
/// </summary>
public sealed class CreateAccountIntegrationItemCommandValidator
    : AbstractValidator<CreateAccountIntegrationItemCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="CreateAccountIntegrationItemCommand"/>.
    /// </summary>
    public CreateAccountIntegrationItemCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
        RuleFor(v => v.Payload.ItemType)
            .NotEmpty()
            .MaximumLength(32)
            .Must(static t => string.Equals(t, "PAT", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Only Personal Access Tokens (PAT) are supported.")
            .When(v => v.Payload is not null);
        RuleFor(v => v.Payload.Name).NotEmpty().MaximumLength(120).When(v => v.Payload is not null);
        RuleFor(v => v.Payload.Description)
            .MaximumLength(500)
            .When(v => v.Payload is not null && v.Payload.Description is not null);
        RuleFor(v => v.Payload.ExpiresInDays)
            .InclusiveBetween(1, 365)
            .When(v => v.Payload is not null);
        RuleForEach(v => v.Payload.AllowedCidrs!)
            .Must(SovereignAccountSecurityEvaluator.IsValidCidrEntry)
            .WithMessage("Invalid CIDR allowlist entry.")
            .When(v => v.Payload?.AllowedCidrs is not null);
    }
}
