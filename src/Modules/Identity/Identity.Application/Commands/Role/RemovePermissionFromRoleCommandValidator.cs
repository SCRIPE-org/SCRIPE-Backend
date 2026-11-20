using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for RemovePermissionFromRoleCommand.
/// </summary>
public sealed class RemovePermissionFromRoleCommandValidator
    : AbstractValidator<RemovePermissionFromRoleCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RemovePermissionFromRoleCommandValidator"/> class.
    /// </summary>
    public RemovePermissionFromRoleCommandValidator()
    {
        RuleFor(v => v.RoleId).NotEmpty();
        RuleFor(v => v.PermissionId).NotEmpty();
    }
}
