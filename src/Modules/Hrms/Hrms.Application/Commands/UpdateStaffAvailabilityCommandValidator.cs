using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for UpdateStaffAvailabilityCommand.
/// </summary>
public sealed class UpdateStaffAvailabilityCommandValidator : AbstractValidator<UpdateStaffAvailabilityCommand>
{
    public UpdateStaffAvailabilityCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.StaffMemberId).NotEmpty();
            RuleFor(v => v.StartTime).NotEmpty().MaximumLength(200);
            RuleFor(v => v.EndTime).NotEmpty().MaximumLength(200);
    }
}
