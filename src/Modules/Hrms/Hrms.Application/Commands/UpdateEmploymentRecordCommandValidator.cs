using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for UpdateEmploymentRecordCommandValidator.
/// </summary>
public sealed class UpdateEmploymentRecordCommandValidator : AbstractValidator<UpdateEmploymentRecordCommand>
{
    public UpdateEmploymentRecordCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.StaffMemberId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.EmploymentType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.StartDate).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
