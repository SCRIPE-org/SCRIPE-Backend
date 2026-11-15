using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for UpdateTenantPermissionsCommand.
/// </summary>
public sealed class UpdateTenantPermissionsCommandValidator
    : AbstractValidator<UpdateTenantPermissionsCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateTenantPermissionsCommandValidator"/> class.
    /// </summary>
    public UpdateTenantPermissionsCommandValidator()
    {
        RuleFor(v => v.TenantId).NotEmpty();
        RuleFor(v => v.PermissionIds).NotEmpty();
    }
}
