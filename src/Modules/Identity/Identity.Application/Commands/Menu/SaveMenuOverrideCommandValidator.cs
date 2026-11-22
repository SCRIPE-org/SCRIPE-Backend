using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validator for SaveMenuOverrideCommand.
/// </summary>
public sealed class SaveMenuOverrideCommandValidator : AbstractValidator<SaveMenuOverrideCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SaveMenuOverrideCommandValidator"/> class.
    /// </summary>
    public SaveMenuOverrideCommandValidator()
    {
        RuleFor(v => v.MenuItemId).NotEmpty();
        RuleFor(v => v.NameEnOverride).MaximumLength(200).When(v => v.NameEnOverride != null);
        RuleFor(v => v.NameArOverride).MaximumLength(200).When(v => v.NameArOverride != null);
    }
}
