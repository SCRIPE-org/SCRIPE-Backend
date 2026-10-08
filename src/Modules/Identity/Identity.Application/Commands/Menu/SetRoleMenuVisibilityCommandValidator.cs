using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validator for SetRoleMenuVisibilityCommand.
/// </summary>
public sealed class SetRoleMenuVisibilityCommandValidator : AbstractValidator<SetRoleMenuVisibilityCommand>
{
    public SetRoleMenuVisibilityCommandValidator()
    {
            RuleFor(v => v.RoleId).NotEmpty();
            RuleFor(v => v.MenuItemId).NotEmpty();
    }
}
