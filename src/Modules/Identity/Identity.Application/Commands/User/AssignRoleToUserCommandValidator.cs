using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for AssignRoleToAdminCommand.
/// </summary>
public sealed class AssignRoleToUserCommandValidator : AbstractValidator<AssignRoleToUserCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AssignRoleToAdminCommandValidator"/> class.
    /// </summary>
    public AssignRoleToUserCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.RoleId).NotEmpty();
    }
}
