using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>Command to delete a single key-value entry from a plugin's data store.</summary>
/// <param name="CallerInstallationId">
/// The installation identity of the authenticated caller (the plugin token's own
/// installation ID, resolved server-side -- never client-supplied). Must equal
/// <paramref name="InstallationId"/>: a plugin token issued to installation A must not
/// be able to delete installation B's data, even within the same tenant.
/// </param>
/// <summary>
/// Represents the DeletePluginDataCommand type.
/// </summary>
public sealed record DeletePluginDataCommand(
    Guid InstallationId,
    Guid TenantId,
    string Namespace,
    string Key,
    Guid CallerInstallationId
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["PluginData:"];
    public string RequiredFeatureName => "Plugins.Enabled";
}
