using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validator for DeleteMenuItemCommand.
/// </summary>
public sealed class DeleteMenuItemCommandValidator : AbstractValidator<DeleteMenuItemCommand>
{
    public DeleteMenuItemCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
