using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for CreateQualificationCommandValidator.
/// </summary>
public sealed class CreateQualificationCommandValidator : AbstractValidator<CreateQualificationCommand>
{
    public CreateQualificationCommandValidator()
    {
            RuleFor(v => v.StaffMemberId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Title).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Institution).MaximumLength(200);
        }
}
