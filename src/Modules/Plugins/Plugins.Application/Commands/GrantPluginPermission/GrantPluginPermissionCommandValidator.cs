using FluentValidation;

namespace Plugins.Application.Commands.GrantPluginPermission;

/// <summary>
/// Validator for GrantPluginPermissionCommand.
/// </summary>
public sealed class GrantPluginPermissionCommandValidator : AbstractValidator<GrantPluginPermissionCommand>
{
    public GrantPluginPermissionCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.GrantedByUserId).NotEmpty();
            RuleFor(v => v.Permission).NotEmpty().MaximumLength(200);
    }
}
