using FluentValidation;

namespace Hrms.Application.Commands;

public class CreateManualAttendancePunchCommandValidator
    : AbstractValidator<CreateManualAttendancePunchCommand>
{
    public CreateManualAttendancePunchCommandValidator()
    {
        RuleFor(x => x.Request.StaffMemberId).NotEmpty().WithMessage("StaffMemberId is required.");

        RuleFor(x => x.Request)
            .Must(x =>
                !x.CheckInTime.HasValue
                || !x.CheckOutTime.HasValue
                || x.CheckOutTime.Value >= x.CheckInTime.Value
            )
            .WithMessage("CheckOutTime cannot be earlier than CheckInTime.");
    }
}
