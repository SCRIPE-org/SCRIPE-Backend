using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for AssignRoleToAdminCommand
/// </summary>
public sealed class AssignRoleToAdminCommandValidator : AbstractValidator<AssignRoleToAdminCommand>
{
    public AssignRoleToAdminCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RoleId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TenantId).MaximumLength(200);
            RuleFor(v => v.Encrypted).NotNull();
            RuleFor(v => v.false).NotNull();
            RuleFor(v => v.null).NotNull();
        }
}
