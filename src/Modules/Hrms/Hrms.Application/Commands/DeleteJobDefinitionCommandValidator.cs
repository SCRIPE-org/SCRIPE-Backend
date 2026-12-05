using FluentValidation;

namespace Hrms.Application.Commands;

public sealed class DeleteJobDefinitionCommandValidator
    : AbstractValidator<DeleteJobDefinitionCommand>
{
    public DeleteJobDefinitionCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
