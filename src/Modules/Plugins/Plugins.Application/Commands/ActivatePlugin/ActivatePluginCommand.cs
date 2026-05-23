using Core.Application.Abstractions;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.ActivatePlugin;

/// <summary>Command to re-activate a disabled plugin installation.
/// Requires the Plugins.MaxInstalled feature to validate tenant quota.
/// </summary>
public record ActivatePluginCommand(Guid InstallationId, Guid TenantId) : IRequest<Result>, IRequireFeature
{
    public string RequiredFeatureName => "Plugins.MaxInstalled";
}
