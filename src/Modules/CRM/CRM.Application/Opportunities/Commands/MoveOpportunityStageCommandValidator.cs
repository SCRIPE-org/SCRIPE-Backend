using FluentValidation;

namespace CRM.Application.Opportunities.Commands;

/// <summary>
/// FluentValidation validator for <see cref="MoveOpportunityStageCommand"/>.
/// </summary>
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

        RuleFor(x => x.EstimatedAmount)
            .GreaterThanOrEqualTo(0m)
            .WithMessage("Estimated amount cannot be negative.")
            .When(x => x.EstimatedAmount.HasValue);

        RuleFor(x => x.PrimaryContactRole)
            .MaximumLength(150)
            .WithMessage("Primary contact role cannot exceed 150 characters.")
            .When(x => !string.IsNullOrEmpty(x.PrimaryContactRole));

        RuleFor(x => x.StageTransitionNote)
            .MaximumLength(2000)
            .WithMessage("Stage transition note cannot exceed 2000 characters.")
            .When(x => !string.IsNullOrEmpty(x.StageTransitionNote));
    }
}
