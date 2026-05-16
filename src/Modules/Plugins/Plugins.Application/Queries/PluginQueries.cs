using Core.Application.Common;
using Plugins.Application.DTOs;
using AstraFlow.Mediator;

namespace Plugins.Application.Queries;

public record GetInstalledPluginsQuery(Guid TenantId) : IRequest<Result<List<PluginInstallationResponse>>>;

public record GetPluginCatalogQuery(Guid TenantId) : IRequest<Result<List<PluginCatalogItemResponse>>>;

public record GetPluginDetailsQuery(Guid PluginDefinitionId) : IRequest<Result<PluginDefinitionResponse>>;

public record GetPluginExecutionLogsQuery(Guid InstallationId, Guid TenantId, int Page, int PageSize)
    : IRequest<Result<PagedResult<Plugins.Domain.Entities.PluginExecutionLog>>>;

public record GetPluginDataStoreQuery(Guid InstallationId, Guid TenantId, string Namespace)
    : IRequest<Result<List<PluginDataEntryResponse>>>;
