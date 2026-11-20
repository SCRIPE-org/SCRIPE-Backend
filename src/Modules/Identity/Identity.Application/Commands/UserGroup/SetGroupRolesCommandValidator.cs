using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for SetGroupRolesCommand.
/// </summary>
public sealed class SetGroupRolesCommandValidator : AbstractValidator<SetGroupRolesCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SetGroupRolesCommandValidator"/> class.
    /// </summary>
    public SetGroupRolesCommandValidator()
    {
        RuleFor(v => v.GroupId).NotEmpty();
        RuleFor(v => v.RoleIds).NotEmpty();
    }
}
