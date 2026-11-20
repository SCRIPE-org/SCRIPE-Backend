using FluentValidation;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// FluentValidation validator for <see cref="MoveOpportunityStageCommand"/>.
/// </summary>
public sealed class MoveOpportunityStageCommandValidator
    : AbstractValidator<MoveOpportunityStageCommand>
{
    public MoveOpportunityStageCommandValidator()
    {
        RuleFor(x => x.OpportunityId).NotEmpty().WithMessage("Opportunity ID is required.");

        RuleFor(x => x.TargetStageKey).NotEmpty().WithMessage("Target stage key is required.");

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

        RuleFor(x => x.CloseNotes)
            .MaximumLength(4000)
            .WithMessage("Close notes cannot exceed 4000 characters.")
            .When(x => !string.IsNullOrEmpty(x.CloseNotes));

        RuleFor(x => x.LossReasonCode)
            .MaximumLength(100)
            .WithMessage("Loss reason code cannot exceed 100 characters.")
            .When(x => !string.IsNullOrEmpty(x.LossReasonCode));

        RuleFor(x => x.CompetitorName)
            .MaximumLength(200)
            .WithMessage("Competitor name cannot exceed 200 characters.")
            .When(x => !string.IsNullOrEmpty(x.CompetitorName));

        RuleFor(x => x.ActualAmount)
            .GreaterThanOrEqualTo(0m)
            .WithMessage("Actual amount cannot be negative.")
            .When(x => x.ActualAmount.HasValue);

        RuleFor(x => x.WinReasonCode)
            .MaximumLength(100)
            .WithMessage("Win reason code cannot exceed 100 characters.")
            .When(x => !string.IsNullOrEmpty(x.WinReasonCode));

        RuleFor(x => x.CustomFields)
            .Must(cf => cf == null || cf.Count <= 50)
            .WithMessage("Custom fields count cannot exceed 50.")
            .Must(cf =>
                cf == null
                || !cf.Keys.Any(k =>
                    string.Equals(k, "__proto__", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(k, "constructor", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(k, "prototype", StringComparison.OrdinalIgnoreCase)
                )
            )
            .WithMessage("Custom fields contain invalid or reserved keys.");
    }
}
