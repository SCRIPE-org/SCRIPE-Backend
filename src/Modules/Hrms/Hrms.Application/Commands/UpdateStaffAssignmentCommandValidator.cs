using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for UpdateStaffAssignmentCommandValidator.
/// </summary>
public sealed class UpdateStaffAssignmentCommandValidator : AbstractValidator<UpdateStaffAssignmentCommand>
{
    public UpdateStaffAssignmentCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.StaffMemberId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.OrganizationUnitId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.AssignmentType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ValidFrom).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
