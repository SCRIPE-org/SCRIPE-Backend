using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for RemovePermissionFromRoleCommandValidator.
/// </summary>
public sealed class RemovePermissionFromRoleCommandValidator : AbstractValidator<RemovePermissionFromRoleCommand>
{
    public RemovePermissionFromRoleCommandValidator()
    {
            RuleFor(v => v.RoleId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.PermissionId).NotEmpty().MaximumLength(200);
        }
}
