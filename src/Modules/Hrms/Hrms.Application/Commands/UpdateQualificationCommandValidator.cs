using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for UpdateQualificationCommand.
/// </summary>
public sealed class UpdateQualificationCommandValidator : AbstractValidator<UpdateQualificationCommand>
{
    public UpdateQualificationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.StaffMemberId).NotEmpty();
            RuleFor(v => v.Title).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Institution).MaximumLength(200).When(v => v.Institution != null);
    }
}
