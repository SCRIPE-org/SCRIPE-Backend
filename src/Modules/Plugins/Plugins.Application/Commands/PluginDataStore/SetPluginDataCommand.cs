using Core.Application.Common;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>Command to create or update a key-value entry in a plugin's data store.</summary>
/// <param name="CallerInstallationId">
/// The installation identity of the authenticated caller (the plugin token's own
/// installation ID, i.e. <c>ICurrentUser.Id</c> resolved server-side from the JWT
/// subject claim -- never client-supplied). Must equal <paramref name="InstallationId"/>:
/// a plugin token issued to installation A must not be able to read/write installation
/// B's data store, even within the same tenant.
/// </param>
public sealed record SetPluginDataCommand(
    Guid InstallationId,
    Guid TenantId,
    string Namespace,
    string Key,
    string ValueJson,
    Guid CallerInstallationId
) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Plugins.Enabled";
}
