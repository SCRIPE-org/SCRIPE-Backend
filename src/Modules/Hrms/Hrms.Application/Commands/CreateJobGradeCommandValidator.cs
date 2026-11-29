using FluentValidation;

namespace Hrms.Application.Commands;

public sealed class CreateJobGradeCommandValidator : AbstractValidator<CreateJobGradeCommand>
{
    public CreateJobGradeCommandValidator()
    {
        RuleFor(v => v.Code).NotEmpty().MaximumLength(50);
        RuleFor(v => v.Label).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Description).MaximumLength(1000).When(v => v.Description != null);
    }
}
