using FluentValidation;

namespace Hrms.Application.Commands;

public sealed class DeleteJobGradeCommandValidator : AbstractValidator<DeleteJobGradeCommand>
{
    public DeleteJobGradeCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
