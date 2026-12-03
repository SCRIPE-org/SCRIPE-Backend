using FluentValidation;

namespace Hrms.Application.Commands;

public sealed class UpdateJobDefinitionCommandValidator
    : AbstractValidator<UpdateJobDefinitionCommand>
{
    public UpdateJobDefinitionCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.Code).NotEmpty().MaximumLength(50);
        RuleFor(v => v.Title).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Description).MaximumLength(1000).When(v => v.Description != null);
    }
}
