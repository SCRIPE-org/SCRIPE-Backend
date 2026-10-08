using FluentValidation;

namespace Plugins.Application.Commands.UpgradePlugin;

/// <summary>
/// Validator for RollbackPluginInstallationCommandValidator.
/// </summary>
public sealed class RollbackPluginInstallationCommandValidator : AbstractValidator<RollbackPluginInstallationCommand>
{
    public RollbackPluginInstallationCommandValidator()
    {
            RuleFor(v => v.InstallationId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.PreviousVersionId).NotEmpty();
        }
}
