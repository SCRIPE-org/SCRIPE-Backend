using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for DeleteStaffMemberCommand.
/// </summary>
public sealed class DeleteStaffMemberCommandValidator : AbstractValidator<DeleteStaffMemberCommand>
{
    public DeleteStaffMemberCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
