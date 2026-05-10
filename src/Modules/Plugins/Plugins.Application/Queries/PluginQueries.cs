using Core.Application.Common;
using Core.Application.Cqrs;
using Plugins.Application.DTOs;

namespace Plugins.Application.Queries;

public record GetInstalledPluginsQuery(Guid TenantId) : IQuery<List<PluginInstallationResponse>>;

public record GetPluginCatalogQuery(Guid TenantId) : IQuery<List<PluginCatalogItemResponse>>;

public record GetPluginDetailsQuery(Guid PluginDefinitionId) : IQuery<PluginDefinitionResponse>;

public record GetPluginExecutionLogsQuery(Guid InstallationId, Guid TenantId, int Page, int PageSize)
    : IQuery<PagedResult<Plugins.Domain.Entities.PluginExecutionLog>>;

public record GetPluginDataStoreQuery(Guid InstallationId, Guid TenantId, string Namespace)
    : IQuery<List<PluginDataEntryResponse>>;
