using FluentValidation;

namespace Plugins.Application.Commands.RevokePluginPermission;

/// <summary>
/// Validator for RevokePluginPermissionCommandValidator.
/// </summary>
public sealed class RevokePluginPermissionCommandValidator : AbstractValidator<RevokePluginPermissionCommand>
{
    public RevokePluginPermissionCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.Permission).NotEmpty().MaximumLength(200);
        }
}
