using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for UpdateTenantPermissionsCommand.
/// </summary>
public sealed class UpdateTenantPermissionsCommandValidator : AbstractValidator<UpdateTenantPermissionsCommand>
{
    public UpdateTenantPermissionsCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.PermissionIds).NotEmpty();
    }
}
