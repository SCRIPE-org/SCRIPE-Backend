using Core.Application.Common;
using Plugins.Application.DTOs;
using AstraFlow.Mediator;

namespace Plugins.Application.Queries;

/// <summary>Query to retrieve all plugin installations for a specific tenant.</summary>
public record GetInstalledPluginsQuery(Guid TenantId) : IRequest<Result<List<PluginInstallationResponse>>>;

/// <summary>Query to retrieve the plugin catalog with installation status for a specific tenant.</summary>
public record GetPluginCatalogQuery(Guid TenantId) : IRequest<Result<List<PluginCatalogItemResponse>>>;

/// <summary>Query to retrieve all plugin definitions for platform admin management.</summary>
public record GetPluginDefinitionsQuery() : IRequest<Result<List<PluginDefinitionResponse>>>;

/// <summary>Query to retrieve full details of a specific plugin definition.</summary>
public record GetPluginDetailsQuery(Guid PluginDefinitionId) : IRequest<Result<PluginDefinitionResponse>>;

/// <summary>Query to retrieve paginated execution logs for a specific plugin installation.</summary>
public record GetPluginExecutionLogsQuery(Guid InstallationId, Guid TenantId, int Page, int PageSize)
    : IRequest<Result<PagedResult<PluginExecutionLogResponse>>>;

/// <summary>Query to retrieve all data store entries within a namespace for a specific plugin installation.</summary>
public record GetPluginDataStoreQuery(Guid InstallationId, Guid TenantId, string Namespace)
    : IRequest<Result<List<PluginDataEntryResponse>>>;
