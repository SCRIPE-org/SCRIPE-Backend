using Core.Application.Common;

namespace Plugins.Application.Commands.UninstallPlugin;

/// <summary>Command to soft-delete a plugin installation, transitioning it to Uninstalling status.</summary>
/// <summary>
/// Represents the UninstallPluginCommand type.
/// </summary>
public sealed record UninstallPluginCommand(Guid InstallationId, Guid TenantId) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Plugins.Enabled";
}
