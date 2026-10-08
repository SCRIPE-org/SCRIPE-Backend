using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for UpdateStaffMemberCommand.
/// </summary>
public sealed class UpdateStaffMemberCommandValidator : AbstractValidator<UpdateStaffMemberCommand>
{
    public UpdateStaffMemberCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.FirstName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.LastName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Email).MaximumLength(200).When(v => v.Email != null);
            RuleFor(v => v.JobTitle).MaximumLength(200).When(v => v.JobTitle != null);
    }
}
