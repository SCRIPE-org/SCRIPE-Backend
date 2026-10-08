using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for UpdateStaffCompetencyCommandValidator.
/// </summary>
public sealed class UpdateStaffCompetencyCommandValidator : AbstractValidator<UpdateStaffCompetencyCommand>
{
    public UpdateStaffCompetencyCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.StaffMemberId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.CompetencyName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Level).NotEmpty().MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
