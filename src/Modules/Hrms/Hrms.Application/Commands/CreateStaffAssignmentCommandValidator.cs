using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for CreateStaffAssignmentCommandValidator.
/// </summary>
public sealed class CreateStaffAssignmentCommandValidator : AbstractValidator<CreateStaffAssignmentCommand>
{
    public CreateStaffAssignmentCommandValidator()
    {
            RuleFor(v => v.StaffMemberId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.OrganizationUnitId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.AssignmentType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ValidFrom).NotNull();
        }
}
