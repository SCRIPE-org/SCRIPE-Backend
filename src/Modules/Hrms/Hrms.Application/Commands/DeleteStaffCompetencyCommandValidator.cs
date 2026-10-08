using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for DeleteStaffCompetencyCommandValidator.
/// </summary>
public sealed class DeleteStaffCompetencyCommandValidator : AbstractValidator<DeleteStaffCompetencyCommand>
{
    public DeleteStaffCompetencyCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
