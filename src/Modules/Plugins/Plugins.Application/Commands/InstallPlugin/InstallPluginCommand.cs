using Core.Application.Abstractions;
using Core.Application.Cqrs;

namespace Plugins.Application.Commands.InstallPlugin;

public record InstallPluginCommand(
    Guid PluginDefinitionId,
    Guid TenantId,
    Guid InstalledByUserId,
    string? SettingsJson
) : ICommand<Guid>, IRequireFeature
{
    public string RequiredFeatureName => "Plugins.MarketplaceInstall";
}
