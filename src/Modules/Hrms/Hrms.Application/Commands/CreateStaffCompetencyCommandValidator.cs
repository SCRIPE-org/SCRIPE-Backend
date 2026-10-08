using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for CreateStaffCompetencyCommandValidator.
/// </summary>
public sealed class CreateStaffCompetencyCommandValidator : AbstractValidator<CreateStaffCompetencyCommand>
{
    public CreateStaffCompetencyCommandValidator()
    {
            RuleFor(v => v.StaffMemberId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.CompetencyName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Level).NotEmpty().MaximumLength(200);
        }
}
