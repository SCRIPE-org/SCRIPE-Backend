using FluentValidation;

namespace CRM.Application.Accounts.Commands;

public sealed class CreateAccountCommandValidator : AbstractValidator<CreateAccountCommand>
{
    public CreateAccountCommandValidator()
    {
        RuleFor(x => x.PartyId)
            .NotEmpty()
            .WithMessage("A valid PartyKernel Organization reference is required.");

        RuleFor(x => x.CommercialTierCode)
            .MaximumLength(50)
            .WithMessage("Commercial tier code cannot exceed 50 characters.");

        RuleFor(x => x.PreferredCurrencyCode)
            .MaximumLength(3)
            .WithMessage("Currency code must be a 3-letter ISO code.");

        RuleFor(x => x.CommercialNotes)
            .MaximumLength(2000)
            .WithMessage("Commercial notes cannot exceed 2000 characters.");
    }
}
