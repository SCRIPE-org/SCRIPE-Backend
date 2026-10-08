using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for CreateEmploymentRecordCommandValidator.
/// </summary>
public sealed class CreateEmploymentRecordCommandValidator : AbstractValidator<CreateEmploymentRecordCommand>
{
    public CreateEmploymentRecordCommandValidator()
    {
            RuleFor(v => v.StaffMemberId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.EmploymentType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.StartDate).NotNull();
        }
}
