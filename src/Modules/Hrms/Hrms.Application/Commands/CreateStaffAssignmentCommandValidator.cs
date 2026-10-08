using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for CreateStaffAssignmentCommand.
/// </summary>
public sealed class CreateStaffAssignmentCommandValidator : AbstractValidator<CreateStaffAssignmentCommand>
{
    public CreateStaffAssignmentCommandValidator()
    {
            RuleFor(v => v.StaffMemberId).NotEmpty();
            RuleFor(v => v.OrganizationUnitId).NotEmpty();
            RuleFor(v => v.AssignmentType).NotEmpty().MaximumLength(200);
    }
}
