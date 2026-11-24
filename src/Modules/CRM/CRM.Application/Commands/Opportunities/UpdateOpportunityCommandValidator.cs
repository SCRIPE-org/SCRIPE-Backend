using FluentValidation;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// FluentValidation validator for <see cref="UpdateOpportunityCommand"/>.
/// </summary>
public sealed class UpdateOpportunityCommandValidator : AbstractValidator<UpdateOpportunityCommand>
{
    public UpdateOpportunityCommandValidator()
    {
        RuleFor(x => x.OpportunityId).NotEmpty().WithMessage("Opportunity ID is required.");

        When(
            x => x.Title is not null,
            () =>
            {
                RuleFor(x => x.Title!)
                    .NotEmpty()
                    .WithMessage("Title is required.")
                    .MaximumLength(240)
                    .WithMessage("Title must not exceed 240 characters.");
            }
        );

        When(
            x => x.EstimatedAmount.HasValue,
            () =>
            {
                RuleFor(x => x.EstimatedAmount!.Value)
                    .GreaterThanOrEqualTo(0)
                    .WithMessage("Estimated amount cannot be negative.");
            }
        );

        When(
            x => x.CurrencyCode is not null,
            () =>
            {
                RuleFor(x => x.CurrencyCode!)
                    .NotEmpty()
                    .WithMessage("Currency code is required.")
                    .Length(3)
                    .WithMessage("Currency code must be a 3-character ISO code.");
            }
        );

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithMessage("Idempotency key is required.")
            .Length(8, 128)
            .WithMessage("Idempotency key must be between 8 and 128 characters.");
    }
}
