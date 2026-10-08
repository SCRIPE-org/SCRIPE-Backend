using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for UpdateTenantPermissionsCommandValidator.
/// </summary>
public sealed class UpdateTenantPermissionsCommandValidator : AbstractValidator<UpdateTenantPermissionsCommand>
{
    public UpdateTenantPermissionsCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.PermissionIds).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
