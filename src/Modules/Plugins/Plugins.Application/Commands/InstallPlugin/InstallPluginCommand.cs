using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Idempotency;

namespace Plugins.Application.Commands.InstallPlugin;

/// <summary>
/// Command payload record used to execute state changes for install plugin command.
/// Contains fields such as PluginDefinitionId, TenantId, InstalledByUserId, SettingsJson.
/// </summary>
public sealed record InstallPluginCommand(
    Guid PluginDefinitionId,
    Guid TenantId,
    Guid InstalledByUserId,
    string? SettingsJson
) : ICommand<Guid>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Plugins.MarketplaceInstall";
}
