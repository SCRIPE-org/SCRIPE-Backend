using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for RemoveRoleFromAdminCommandValidator.
/// </summary>
public sealed class RemoveRoleFromAdminCommandValidator : AbstractValidator<RemoveRoleFromAdminCommand>
{
    public RemoveRoleFromAdminCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RoleId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TenantId).MaximumLength(200);
        }
}
