using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.InstallPlugin;

public record InstallPluginCommand(
    Guid PluginDefinitionId,
    Guid TenantId,
    Guid InstalledByUserId,
    string? SettingsJson
) : IRequest<Result<Guid>>, IRequireFeature
{
    public string RequiredFeatureName => "Plugins.MarketplaceInstall";
}
