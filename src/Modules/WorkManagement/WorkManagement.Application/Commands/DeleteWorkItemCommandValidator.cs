using FluentValidation;

namespace WorkManagement.Application.Commands;

/// <summary>
/// Validator for DeleteWorkItemCommand.
/// </summary>
public sealed class DeleteWorkItemCommandValidator : AbstractValidator<DeleteWorkItemCommand>
{
    public DeleteWorkItemCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
