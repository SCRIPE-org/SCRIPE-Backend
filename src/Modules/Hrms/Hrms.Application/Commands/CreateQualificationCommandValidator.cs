using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for CreateQualificationCommand.
/// </summary>
public sealed class CreateQualificationCommandValidator : AbstractValidator<CreateQualificationCommand>
{
    public CreateQualificationCommandValidator()
    {
            RuleFor(v => v.StaffMemberId).NotEmpty();
            RuleFor(v => v.Title).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Institution).MaximumLength(200).When(v => v.Institution != null);
    }
}
