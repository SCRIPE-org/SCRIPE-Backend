using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for CreateEmploymentRecordCommand.
/// </summary>
public sealed class CreateEmploymentRecordCommandValidator : AbstractValidator<CreateEmploymentRecordCommand>
{
    public CreateEmploymentRecordCommandValidator()
    {
            RuleFor(v => v.StaffMemberId).NotEmpty();
            RuleFor(v => v.EmploymentType).NotEmpty().MaximumLength(200);
    }
}
