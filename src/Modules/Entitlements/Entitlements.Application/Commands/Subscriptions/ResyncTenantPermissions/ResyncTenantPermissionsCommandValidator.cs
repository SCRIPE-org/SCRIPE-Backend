using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.ResyncTenantPermissions;

/// <summary>
/// Validator for ResyncTenantPermissionsCommandValidator.
/// </summary>
public sealed class ResyncTenantPermissionsCommandValidator : AbstractValidator<ResyncTenantPermissionsCommand>
{
    public ResyncTenantPermissionsCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
        }
}
