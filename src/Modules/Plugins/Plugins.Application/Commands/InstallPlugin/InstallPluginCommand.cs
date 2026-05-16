using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.InstallPlugin;

/// <summary>
/// Command to install a published plugin into a tenant.
/// Requires the "Plugins.MarketplaceInstall" feature to be enabled.
/// </summary>
public record InstallPluginCommand(
    Guid PluginDefinitionId,
    Guid TenantId,
    Guid InstalledByUserId,
    string? SettingsJson
) : IRequest<Result<Guid>>, IRequireFeature
{
    public string RequiredFeatureName => "Plugins.MarketplaceInstall";
}
