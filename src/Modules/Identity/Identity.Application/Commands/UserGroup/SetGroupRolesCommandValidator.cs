using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for SetGroupRolesCommand.
/// </summary>
public sealed class SetGroupRolesCommandValidator : AbstractValidator<SetGroupRolesCommand>
{
    public SetGroupRolesCommandValidator()
    {
            RuleFor(v => v.GroupId).NotEmpty();
            RuleFor(v => v.RoleIds).NotEmpty();
    }
}
