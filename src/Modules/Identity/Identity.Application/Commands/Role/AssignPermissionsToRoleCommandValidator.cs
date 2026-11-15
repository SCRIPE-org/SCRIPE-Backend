using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for AssignPermissionsToRoleCommand.
/// </summary>
public sealed class AssignPermissionsToRoleCommandValidator
    : AbstractValidator<AssignPermissionsToRoleCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AssignPermissionsToRoleCommandValidator"/> class.
    /// </summary>
    public AssignPermissionsToRoleCommandValidator()
    {
        RuleFor(v => v.RoleId).NotEmpty();
        RuleFor(v => v.Permissions).NotNull();
    }
}
