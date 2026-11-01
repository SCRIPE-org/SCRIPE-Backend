using FluentValidation;

namespace CRM.Application.Opportunities.Commands;

public sealed class MoveOpportunityStageCommandValidator : AbstractValidator<MoveOpportunityStageCommand>
{
    public MoveOpportunityStageCommandValidator()
    {
        RuleFor(x => x.OpportunityId)
            .NotEmpty()
            .WithMessage("Opportunity ID is required.");

        RuleFor(x => x.TargetStageKey)
            .NotEmpty()
            .WithMessage("Target stage key is required.");

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithMessage("Idempotency key is required.")
            .Length(8, 128)
            .WithMessage("Idempotency key must be between 8 and 128 characters.");
    }
}
