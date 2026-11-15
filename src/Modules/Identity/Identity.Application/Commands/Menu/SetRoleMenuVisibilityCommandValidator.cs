using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validator for SetRoleMenuVisibilityCommand.
/// </summary>
public sealed class SetRoleMenuVisibilityCommandValidator
    : AbstractValidator<SetRoleMenuVisibilityCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SetRoleMenuVisibilityCommandValidator"/> class.
    /// </summary>
    public SetRoleMenuVisibilityCommandValidator()
    {
        RuleFor(v => v.RoleId).NotEmpty();
        RuleFor(v => v.MenuItemId).NotEmpty();
    }
}
