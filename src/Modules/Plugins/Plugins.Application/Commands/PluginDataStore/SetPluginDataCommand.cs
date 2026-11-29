using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>Command to create or update a key-value entry in a plugin's data store.</summary>
/// <param name="CallerInstallationId">
/// The installation identity of the authenticated caller (the plugin token's own
/// installation ID, i.e. <c>ICurrentUser.Id</c> resolved server-side from the JWT
/// subject claim -- never client-supplied). Must equal <paramref name="InstallationId"/>:
/// a plugin token issued to installation A must not be able to read/write installation
/// B's data store, even within the same tenant.
/// </param>
/// <summary>
/// Represents the SetPluginDataCommand type.
/// </summary>
public sealed record SetPluginDataCommand(
    Guid InstallationId,
    Guid TenantId,
    string Namespace,
    string Key,
    string ValueJson,
    Guid CallerInstallationId
) : ICommand, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Plugins.Enabled";

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "plugindatastore" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>PluginDataStoreController</c>
    /// (lowercased controller name minus the "Controller" suffix; the controller carries no
    /// explicit <c>[Resource]</c> attribute). Own controller, not shared with the
    /// <c>plugincatalog</c> surface. Restriction candidate: <see cref="ValueJson"/>.
    /// </summary>
    public string RestrictableResource => "plugindatastore";
}
