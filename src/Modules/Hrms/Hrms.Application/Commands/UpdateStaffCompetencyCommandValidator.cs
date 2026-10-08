using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for UpdateStaffCompetencyCommand.
/// </summary>
public sealed class UpdateStaffCompetencyCommandValidator : AbstractValidator<UpdateStaffCompetencyCommand>
{
    public UpdateStaffCompetencyCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.StaffMemberId).NotEmpty();
            RuleFor(v => v.CompetencyName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Level).NotEmpty().MaximumLength(200);
    }
}
