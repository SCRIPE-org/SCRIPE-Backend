using FluentValidation;

namespace Hrms.Application.Commands;

public sealed class UpdateJobGradeCommandValidator : AbstractValidator<UpdateJobGradeCommand>
{
    public UpdateJobGradeCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.Code).NotEmpty().MaximumLength(50);
        RuleFor(v => v.Label).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Description).MaximumLength(1000).When(v => v.Description != null);
    }
}
