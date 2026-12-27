using FluentValidation;

namespace CRM.Application.Commands.Accounts;

/// <summary>
/// Validates <see cref="CreateAccountCommand"/> input fields and idempotency key constraints.
/// </summary>
public sealed class CreateAccountCommandValidator : AbstractValidator<CreateAccountCommand>
{
    public CreateAccountCommandValidator()
    {
        RuleFor(x => x.CanonicalContactId)
            .NotEmpty()
            .When(x => string.IsNullOrWhiteSpace(x.OrganizationNameEn))
            .WithMessage("An Organization name or existing Organization selection is required.");

        RuleFor(x => x.OrganizationNameEn)
            .MaximumLength(200)
            .WithMessage("Organization name cannot exceed 200 characters.");

        RuleFor(x => x.CommercialTierCode)
            .MaximumLength(50)
            .WithMessage("Commercial tier code cannot exceed 50 characters.");

        RuleFor(x => x.PreferredCurrencyCode)
            .MaximumLength(3)
            .WithMessage("Currency code must be a 3-letter ISO code.");

        RuleFor(x => x.CommercialNotes)
            .MaximumLength(2000)
            .WithMessage("Commercial notes cannot exceed 2000 characters.");

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithMessage("Idempotency-Key header is required.")
            .Length(8, 128)
            .WithMessage("Idempotency-Key must be between 8 and 128 characters.");
    }
}
