using FluentValidation;

namespace Hrms.Application.Commands;

public sealed class CreateJobDefinitionCommandValidator
    : AbstractValidator<CreateJobDefinitionCommand>
{
    public CreateJobDefinitionCommandValidator()
    {
        RuleFor(v => v.Code).NotEmpty().MaximumLength(50);
        RuleFor(v => v.Title).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Description).MaximumLength(1000).When(v => v.Description != null);
    }
}
