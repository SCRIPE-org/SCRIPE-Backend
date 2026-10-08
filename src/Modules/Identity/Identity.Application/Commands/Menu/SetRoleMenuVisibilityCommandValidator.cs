using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validator for SetRoleMenuVisibilityCommandValidator.
/// </summary>
public sealed class SetRoleMenuVisibilityCommandValidator : AbstractValidator<SetRoleMenuVisibilityCommand>
{
    public SetRoleMenuVisibilityCommandValidator()
    {
            RuleFor(v => v.RoleId).NotEmpty();
            RuleFor(v => v.MenuItemId).NotEmpty();
            RuleFor(v => v.IsVisible).NotNull();
        }
}
