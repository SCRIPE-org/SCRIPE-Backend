using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for DeleteStaffAssignmentCommand.
/// </summary>
public sealed class DeleteStaffAssignmentCommandValidator : AbstractValidator<DeleteStaffAssignmentCommand>
{
    public DeleteStaffAssignmentCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
