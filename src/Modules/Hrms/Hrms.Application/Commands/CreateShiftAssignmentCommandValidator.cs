using FluentValidation;

namespace Hrms.Application.Commands;

public class CreateShiftAssignmentCommandValidator : AbstractValidator<CreateShiftAssignmentCommand>
{
    public CreateShiftAssignmentCommandValidator()
    {
        RuleFor(x => x.Request.StaffMemberId).NotEmpty().WithMessage("StaffMemberId is required.");

        RuleFor(x => x.Request.ShiftTemplateId)
            .NotEmpty()
            .WithMessage("ShiftTemplateId is required.");
    }
}
