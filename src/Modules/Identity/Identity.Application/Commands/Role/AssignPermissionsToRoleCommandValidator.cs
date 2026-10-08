using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for AssignPermissionsToRoleCommand.
/// </summary>
public sealed class AssignPermissionsToRoleCommandValidator : AbstractValidator<AssignPermissionsToRoleCommand>
{
    public AssignPermissionsToRoleCommandValidator()
    {
            RuleFor(v => v.RoleId).NotEmpty();
            RuleFor(v => v.Permissions).NotNull();
    }
}
