using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for DeleteStaffMemberCommandValidator.
/// </summary>
public sealed class DeleteStaffMemberCommandValidator : AbstractValidator<DeleteStaffMemberCommand>
{
    public DeleteStaffMemberCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
