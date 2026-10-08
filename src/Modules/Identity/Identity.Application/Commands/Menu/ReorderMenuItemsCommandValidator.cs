using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validator for ReorderMenuItemsCommand.
/// </summary>
public sealed class ReorderMenuItemsCommandValidator : AbstractValidator<ReorderMenuItemsCommand>
{
    public ReorderMenuItemsCommandValidator()
    {
            RuleFor(v => v.Items).NotNull();
    }
}
