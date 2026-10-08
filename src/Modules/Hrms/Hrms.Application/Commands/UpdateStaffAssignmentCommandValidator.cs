using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for UpdateStaffAssignmentCommand.
/// </summary>
public sealed class UpdateStaffAssignmentCommandValidator : AbstractValidator<UpdateStaffAssignmentCommand>
{
    public UpdateStaffAssignmentCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.StaffMemberId).NotEmpty();
            RuleFor(v => v.OrganizationUnitId).NotEmpty();
            RuleFor(v => v.AssignmentType).NotEmpty().MaximumLength(200);
    }
}
