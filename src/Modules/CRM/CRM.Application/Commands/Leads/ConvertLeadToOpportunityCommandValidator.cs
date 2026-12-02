using FluentValidation;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// FluentValidation validator for <see cref="ConvertLeadToOpportunityCommand"/>.
/// </summary>
public sealed class ConvertLeadToOpportunityCommandValidator
    : AbstractValidator<ConvertLeadToOpportunityCommand>
{
    public ConvertLeadToOpportunityCommandValidator()
    {
        RuleFor(x => x.LeadId).NotEmpty().WithMessage("Lead ID is required.");

        RuleFor(x => x.OpportunityTitle)
            .NotEmpty()
            .WithMessage("Opportunity title is required.")
            .MaximumLength(240)
            .WithMessage("Opportunity title cannot exceed 240 characters.");

        RuleFor(x => x.EstimatedAmount)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Estimated amount cannot be negative.");

        When(
            x => x.CurrencyCode is not null,
            () =>
            {
                RuleFor(x => x.CurrencyCode!)
                    .NotEmpty()
                    .Length(3)
                    .WithMessage("Currency code must be an active ISO 4217 3-letter code.");
            }
        );

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithMessage("Idempotency key is required.")
            .Length(8, 128)
            .WithMessage("Idempotency key must be between 8 and 128 characters.");
    }
}
