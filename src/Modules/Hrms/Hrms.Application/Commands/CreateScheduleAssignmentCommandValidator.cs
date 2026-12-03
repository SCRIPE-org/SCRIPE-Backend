using FluentValidation;

namespace Hrms.Application.Commands;

public class CreateScheduleAssignmentCommandValidator
    : AbstractValidator<CreateScheduleAssignmentCommand>
{
    public CreateScheduleAssignmentCommandValidator()
    {
        RuleFor(x => x.Request.StaffMemberId).NotEmpty().WithMessage("StaffMemberId is required.");

        RuleFor(x => x.Request.WorkScheduleId)
            .NotEmpty()
            .WithMessage("WorkScheduleId is required.");

        RuleFor(x => x.Request)
            .Must(x =>
                !x.EffectiveEndDate.HasValue || x.EffectiveEndDate.Value >= x.EffectiveStartDate
            )
            .WithMessage("EffectiveEndDate cannot be earlier than EffectiveStartDate.");
    }
}
