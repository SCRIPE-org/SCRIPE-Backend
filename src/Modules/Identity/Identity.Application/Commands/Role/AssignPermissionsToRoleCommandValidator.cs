using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for AssignPermissionsToRoleCommandValidator.
/// </summary>
public sealed class AssignPermissionsToRoleCommandValidator : AbstractValidator<AssignPermissionsToRoleCommand>
{
    public AssignPermissionsToRoleCommandValidator()
    {
            RuleFor(v => v.RoleId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Permissions).NotNull();
        }
}
