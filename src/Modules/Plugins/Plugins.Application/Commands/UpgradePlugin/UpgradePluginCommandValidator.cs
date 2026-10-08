using FluentValidation;

namespace Plugins.Application.Commands.UpgradePlugin;

/// <summary>
/// Validator for UpgradePluginCommandValidator.
/// </summary>
public sealed class UpgradePluginCommandValidator : AbstractValidator<UpgradePluginCommand>
{
    public UpgradePluginCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.NewVersionId).NotEmpty();
        }
}
