using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validator for SaveMenuOverrideCommandValidator.
/// </summary>
public sealed class SaveMenuOverrideCommandValidator : AbstractValidator<SaveMenuOverrideCommand>
{
    public SaveMenuOverrideCommandValidator()
    {
            RuleFor(v => v.MenuItemId).NotEmpty();
            RuleFor(v => v.Scope).NotNull();
            RuleFor(v => v.NameEnOverride).MaximumLength(200);
            RuleFor(v => v.NameArOverride).MaximumLength(200);
            RuleFor(v => v.IsHidden).NotNull();
        }
}
