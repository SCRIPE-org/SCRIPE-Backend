using Core.Application.Common;

namespace Plugins.Application.Commands.UpgradePlugin;

/// <summary>
/// Command payload record used to execute state changes for rollback plugin installation command.
/// Contains fields such as InstallationId, TenantId, PreviousVersionId.
/// </summary>
public sealed record RollbackPluginInstallationCommand(
    Guid InstallationId,
    Guid TenantId,
    Guid PreviousVersionId
) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Plugins.Enabled";
}
