using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for DeleteStaffAssignmentCommandValidator.
/// </summary>
public sealed class DeleteStaffAssignmentCommandValidator : AbstractValidator<DeleteStaffAssignmentCommand>
{
    public DeleteStaffAssignmentCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
