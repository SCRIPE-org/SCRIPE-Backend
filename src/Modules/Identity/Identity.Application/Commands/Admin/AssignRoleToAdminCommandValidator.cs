using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for AssignRoleToAdminCommand
/// </summary>
public sealed class AssignRoleToAdminCommandValidator : AbstractValidator<AssignRoleToAdminCommand>
{
    public AssignRoleToAdminCommandValidator()
    {
        RuleFor(x => x.AdminId).NotEmpty();
        RuleFor(x => x.RoleId).NotEmpty();
    }
}
