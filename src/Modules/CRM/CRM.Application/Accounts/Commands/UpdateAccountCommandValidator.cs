using FluentValidation;

namespace CRM.Application.Accounts.Commands;

/// <summary>
/// Validates <see cref="UpdateAccountCommand"/> input fields.
/// </summary>
public sealed class UpdateAccountCommandValidator : AbstractValidator<UpdateAccountCommand>
{
    public UpdateAccountCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage("A valid account ID is required.");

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
            .MaximumLength(255)
            .WithMessage("IdempotencyKey cannot exceed 255 characters.")
            .When(x => !string.IsNullOrEmpty(x.IdempotencyKey));
    }
}
