using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for RemoveRoleFromAdminCommand.
/// </summary>
public sealed class RemoveRoleFromUserCommandValidator
    : AbstractValidator<RemoveRoleFromUserCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveRoleFromAdminCommandValidator"/> class.
    /// </summary>
    public RemoveRoleFromUserCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.RoleId).NotEmpty();
    }
}
