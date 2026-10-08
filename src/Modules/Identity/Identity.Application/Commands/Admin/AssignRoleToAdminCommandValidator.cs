using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for AssignRoleToAdminCommand.
/// </summary>
public sealed class AssignRoleToAdminCommandValidator : AbstractValidator<AssignRoleToAdminCommand>
{
    public AssignRoleToAdminCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty();
            RuleFor(v => v.RoleId).NotEmpty();
    }
}
