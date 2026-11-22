using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for AssignRoleToAdminCommand.
/// </summary>
public sealed class AssignRoleToAdminCommandValidator : AbstractValidator<AssignRoleToAdminCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AssignRoleToAdminCommandValidator"/> class.
    /// </summary>
    public AssignRoleToAdminCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.RoleId).NotEmpty();
    }
}
