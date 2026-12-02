using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validator for DeleteMenuItemCommand.
/// </summary>
public sealed class DeleteMenuItemCommandValidator : AbstractValidator<DeleteMenuItemCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteMenuItemCommandValidator"/> class.
    /// </summary>
    public DeleteMenuItemCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
