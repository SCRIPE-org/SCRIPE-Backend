using AstraFlow.Mediator;
using Core.Application.Common;
using Plugins.Application.DTOs;

namespace Plugins.Application.Queries;

/// <summary>Query to retrieve all plugin installations for a specific tenant.</summary>
/// <summary>
/// Represents the GetInstalledPluginsQuery type.
/// </summary>
public sealed record GetInstalledPluginsQuery(Guid TenantId)
    : IQuery<Result<List<PluginInstallationResponse>>>;

/// <summary>Query to retrieve the plugin catalog with installation status for a specific tenant.</summary>
/// <summary>
/// Represents the GetPluginCatalogQuery type.
/// </summary>
public sealed record GetPluginCatalogQuery(Guid TenantId)
    : IQuery<Result<List<PluginCatalogItemResponse>>>;

/// <summary>Query to retrieve all plugin definitions for platform admin management.</summary>
/// <summary>
/// Represents the GetPluginDefinitionsQuery type.
/// </summary>
public sealed record GetPluginDefinitionsQuery() : IQuery<Result<List<PluginDefinitionResponse>>>;

/// <summary>Query to retrieve full details of a specific plugin definition.</summary>
/// <summary>
/// Represents the GetPluginDetailsQuery type.
/// </summary>
public sealed record GetPluginDetailsQuery(Guid PluginDefinitionId)
    : IQuery<Result<PluginDefinitionResponse>>;

/// <summary>Query to retrieve paginated execution logs for a specific plugin installation.</summary>
/// <summary>
/// Represents the GetPluginExecutionLogsQuery type.
/// </summary>
public sealed record GetPluginExecutionLogsQuery(
    Guid InstallationId,
    Guid TenantId,
    int Page,
    int PageSize
) : IQuery<Result<PagedResult<PluginExecutionLogResponse>>>;

/// <summary>
/// Query to retrieve a page of data store entries within a namespace for a specific
/// plugin installation. <c>CallerInstallationId</c> is the authenticated caller's own
/// installation identity (resolved server-side from the JWT, never client-supplied) and
/// must equal <c>InstallationId</c>: a plugin token issued to installation A must not be
/// able to read installation B's data store, even within the same tenant.
/// </summary>
public sealed record GetPluginDataStoreQuery(
    Guid InstallationId,
    Guid TenantId,
    string Namespace,
    int Page,
    int PageSize,
    Guid CallerInstallationId
) : IQuery<Result<List<PluginDataEntryResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Plugins.Enabled";
}
