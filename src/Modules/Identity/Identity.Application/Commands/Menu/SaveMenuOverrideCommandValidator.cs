using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validator for SaveMenuOverrideCommand.
/// </summary>
public sealed class SaveMenuOverrideCommandValidator : AbstractValidator<SaveMenuOverrideCommand>
{
    public SaveMenuOverrideCommandValidator()
    {
            RuleFor(v => v.MenuItemId).NotEmpty();
            RuleFor(v => v.NameEnOverride).MaximumLength(200).When(v => v.NameEnOverride != null);
            RuleFor(v => v.NameArOverride).MaximumLength(200).When(v => v.NameArOverride != null);
    }
}
