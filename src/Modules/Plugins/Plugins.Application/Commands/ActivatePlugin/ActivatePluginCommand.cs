using Core.Application.Abstractions;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.ActivatePlugin;

/// <summary>Command to re-activate a disabled plugin installation.
/// Requires the Plugins.MaxInstalled feature to validate tenant quota.
/// </summary>
public sealed record ActivatePluginCommand(Guid InstallationId, Guid TenantId) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Plugins.MaxInstalled";
}
