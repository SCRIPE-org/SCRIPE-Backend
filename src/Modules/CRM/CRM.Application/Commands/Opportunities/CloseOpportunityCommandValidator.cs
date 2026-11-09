using CRM.Domain.Enums;
using FluentValidation;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// FluentValidation validator for <see cref="CloseOpportunityCommand"/>.
/// </summary>
public sealed class CloseOpportunityCommandValidator : AbstractValidator<CloseOpportunityCommand>
{
    public CloseOpportunityCommandValidator()
    {
        RuleFor(x => x.OpportunityId).NotEmpty().WithMessage("Opportunity ID is required.");

        RuleFor(x => x.ExpectedRowVersion)
            .NotEmpty()
            .WithMessage("Expected row version is required.");

        RuleFor(x => x.Outcome)
            .Must(o => o is OpportunityStatus.Won or OpportunityStatus.Lost)
            .WithMessage("Outcome must be Won or Lost.");

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithMessage("Idempotency key is required.")
            .Length(8, 128)
            .WithMessage("Idempotency key must be between 8 and 128 characters.");

        When(
            x => x.Outcome == OpportunityStatus.Won,
            () =>
            {
                RuleFor(x => x.CloseNotes)
                    .NotEmpty()
                    .WithMessage("Close notes are required when closing an opportunity as Won.")
                    .MaximumLength(2000)
                    .WithMessage("Close notes cannot exceed 2000 characters.");
            }
        );

        When(
            x => x.Outcome == OpportunityStatus.Lost,
            () =>
            {
                RuleFor(x => x.LossReasonCode)
                    .NotEmpty()
                    .WithMessage(
                        "Loss reason code is required when closing an opportunity as Lost."
                    )
                    .MaximumLength(100)
                    .WithMessage("Loss reason code cannot exceed 100 characters.");

                RuleFor(x => x.CloseNotes)
                    .MaximumLength(2000)
                    .WithMessage("Close notes cannot exceed 2000 characters.")
                    .When(x => !string.IsNullOrEmpty(x.CloseNotes));

                When(
                    x =>
                        string.Equals(
                            x.LossReasonCode,
                            "competitor",
                            StringComparison.OrdinalIgnoreCase
                        ),
                    () =>
                    {
                        RuleFor(x => x.CompetitorName)
                            .NotEmpty()
                            .WithMessage(
                                "Competitor name is required when closing with loss reason 'competitor'."
                            )
                            .MaximumLength(200)
                            .WithMessage("Competitor name cannot exceed 200 characters.");
                    }
                );
            }
        );
    }
}
