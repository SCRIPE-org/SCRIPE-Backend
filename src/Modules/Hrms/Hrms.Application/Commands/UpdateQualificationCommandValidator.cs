using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for UpdateQualificationCommandValidator.
/// </summary>
public sealed class UpdateQualificationCommandValidator : AbstractValidator<UpdateQualificationCommand>
{
    public UpdateQualificationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.StaffMemberId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Title).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Institution).MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
