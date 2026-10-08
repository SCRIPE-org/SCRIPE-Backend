using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for RemoveRoleFromAdminCommand.
/// </summary>
public sealed class RemoveRoleFromAdminCommandValidator : AbstractValidator<RemoveRoleFromAdminCommand>
{
    public RemoveRoleFromAdminCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty();
            RuleFor(v => v.RoleId).NotEmpty();
    }
}
