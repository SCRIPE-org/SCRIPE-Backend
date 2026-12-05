using FluentValidation;

namespace Hrms.Application.Commands;

public sealed class TransferEmployeeCommandValidator : AbstractValidator<TransferEmployeeCommand>
{
    public TransferEmployeeCommandValidator()
    {
        RuleFor(v => v.StaffMemberId).NotEmpty();
        RuleFor(v => v.NewHomeBranchId).NotEmpty();
        RuleFor(v => v.EffectiveDate).NotEmpty();
        RuleFor(v => v.Reason).MaximumLength(200).When(v => !string.IsNullOrEmpty(v.Reason));
        RuleFor(v => v.Notes).MaximumLength(1000).When(v => !string.IsNullOrEmpty(v.Notes));
    }
}

public sealed class ChangeEmployeeJobCommandValidator : AbstractValidator<ChangeEmployeeJobCommand>
{
    public ChangeEmployeeJobCommandValidator()
    {
        RuleFor(v => v.StaffMemberId).NotEmpty();
        RuleFor(v => v.EffectiveDate).NotEmpty();
        RuleFor(v => v.NewJobTitle)
            .MaximumLength(200)
            .When(v => !string.IsNullOrEmpty(v.NewJobTitle));
        RuleFor(v => v.Reason).MaximumLength(200).When(v => !string.IsNullOrEmpty(v.Reason));
        RuleFor(v => v.Notes).MaximumLength(1000).When(v => !string.IsNullOrEmpty(v.Notes));
    }
}

public sealed class ChangeEmployeeManagerCommandValidator
    : AbstractValidator<ChangeEmployeeManagerCommand>
{
    public ChangeEmployeeManagerCommandValidator()
    {
        RuleFor(v => v.StaffMemberId).NotEmpty();
        RuleFor(v => v.EffectiveDate).NotEmpty();
        RuleFor(v => v.Reason).MaximumLength(200).When(v => !string.IsNullOrEmpty(v.Reason));
        RuleFor(v => v.Notes).MaximumLength(1000).When(v => !string.IsNullOrEmpty(v.Notes));
    }
}

public sealed class EvaluateProbationCommandValidator : AbstractValidator<EvaluateProbationCommand>
{
    private static readonly HashSet<string> AllowedOutcomes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Passed",
        "Extended",
        "Failed",
    };

    public EvaluateProbationCommandValidator()
    {
        RuleFor(v => v.StaffMemberId).NotEmpty();
        RuleFor(v => v.Outcome)
            .NotEmpty()
            .Must(o => AllowedOutcomes.Contains(o))
            .WithMessage("Outcome must be Passed, Extended, or Failed.");

        RuleFor(v => v.NewProbationEndDate)
            .NotEmpty()
            .WithMessage("New probation end date is required when probation is extended.")
            .When(v => string.Equals(v.Outcome, "Extended", StringComparison.OrdinalIgnoreCase));

        RuleFor(v => v.Notes).MaximumLength(1000).When(v => !string.IsNullOrEmpty(v.Notes));
    }
}

public sealed class TerminateEmploymentCommandValidator
    : AbstractValidator<TerminateEmploymentCommand>
{
    public TerminateEmploymentCommandValidator()
    {
        RuleFor(v => v.StaffMemberId).NotEmpty();
        RuleFor(v => v.EndDate).NotEmpty();
        RuleFor(v => v.TerminationReason).NotEmpty().MaximumLength(100);
        RuleFor(v => v.TerminationNotes)
            .MaximumLength(1000)
            .When(v => !string.IsNullOrEmpty(v.TerminationNotes));
    }
}
