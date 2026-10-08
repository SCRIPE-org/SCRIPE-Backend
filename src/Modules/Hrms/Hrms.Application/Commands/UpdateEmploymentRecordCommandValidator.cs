using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for UpdateEmploymentRecordCommand.
/// </summary>
public sealed class UpdateEmploymentRecordCommandValidator : AbstractValidator<UpdateEmploymentRecordCommand>
{
    public UpdateEmploymentRecordCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.StaffMemberId).NotEmpty();
            RuleFor(v => v.EmploymentType).NotEmpty().MaximumLength(200);
    }
}
