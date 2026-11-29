using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validator for ReorderMenuItemsCommand.
/// </summary>
public sealed class ReorderMenuItemsCommandValidator : AbstractValidator<ReorderMenuItemsCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ReorderMenuItemsCommandValidator"/> class.
    /// </summary>
    public ReorderMenuItemsCommandValidator()
    {
        RuleFor(v => v.Items).NotNull();
    }
}
