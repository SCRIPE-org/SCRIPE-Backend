using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for DeleteStaffCompetencyCommand.
/// </summary>
public sealed class DeleteStaffCompetencyCommandValidator : AbstractValidator<DeleteStaffCompetencyCommand>
{
    public DeleteStaffCompetencyCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
