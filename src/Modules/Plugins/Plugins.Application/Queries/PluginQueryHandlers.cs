using Core.Application.Common;
using Plugins.Application.DTOs;
using Plugins.Domain.Entities;
using AstraFlow.Mediator;

namespace Plugins.Application.Queries;

/// <summary>
/// Handles retrieval of all plugin installations for a specific tenant.
/// Returns installation details with plugin definition metadata.
/// </summary>
public class GetInstalledPluginsQueryHandler(
    IPluginInstallationRepository installationRepo
) : IRequestHandler<GetInstalledPluginsQuery, Result<List<PluginInstallationResponse>>>
{
    public async Task<Result<List<PluginInstallationResponse>>> Handle(GetInstalledPluginsQuery request, CancellationToken ct)
    {
        var installations = await installationRepo.GetByTenantAsync(request.TenantId, ct);
        var result = installations.Select(i => new PluginInstallationResponse(
            i.Id,
            i.PluginDefinitionId,
            i.PluginDefinition?.Key ?? string.Empty,
            i.PluginDefinition?.Name ?? string.Empty,
            i.PluginDefinition?.NameAr ?? string.Empty,
            i.PluginDefinition?.IconUrl,
            i.PluginDefinition?.FrontendUrl,   // ← correct field for PluginFrame SDK
            i.Status,
            i.SettingsJson,
            i.InstalledAt,
            i.HealthCheckPassing,
            i.LastHealthCheckAt
        )).ToList();

        return Result.Success(result);
    }
}

/// <summary>
/// Handles plugin catalog retrieval. Returns all published plugins with
/// an IsInstalled flag indicating whether each plugin is installed for the tenant.
/// </summary>
public class GetPluginCatalogQueryHandler(
    IPluginDefinitionRepository pluginRepo,
    IPluginInstallationRepository installationRepo
) : IRequestHandler<GetPluginCatalogQuery, Result<List<PluginCatalogItemResponse>>>
{
    public async Task<Result<List<PluginCatalogItemResponse>>> Handle(GetPluginCatalogQuery request, CancellationToken ct)
    {
        var published = await pluginRepo.GetPublishedAsync(ct);
        var installed = await installationRepo.GetByTenantAsync(request.TenantId, ct);
        var installedIds = installed.Select(i => i.PluginDefinitionId).ToHashSet();

        var result = published.Select(p => new PluginCatalogItemResponse(
            p.Id,
            p.Key,
            p.Name,
            p.NameAr,
            p.Description,
            p.DescriptionAr,
            p.Tier,
            p.IconUrl,
            p.ColorHue,
            p.ColorChroma,
            p.ManifestJson,
            installedIds.Contains(p.Id)
        )).ToList();
        return Result.Success(result);
    }
}

/// <summary>
/// Handles retrieval of ALL plugin definitions for platform admin management.
/// Returns every definition regardless of status (Draft, Published, Deprecated).
/// This is the platform-admin "definitions registry" view — NOT the tenant catalog.
/// </summary>
public class GetPluginDefinitionsQueryHandler(
    IPluginDefinitionRepository pluginRepo
) : IRequestHandler<GetPluginDefinitionsQuery, Result<List<PluginDefinitionResponse>>>
{
    public async Task<Result<List<PluginDefinitionResponse>>> Handle(GetPluginDefinitionsQuery request, CancellationToken ct)
    {
        var definitions = await pluginRepo.GetAllAsync(ct);
        var result = definitions.Select(p => new PluginDefinitionResponse(
            p.Id,
            p.Key,
            p.Name,
            p.NameAr,
            p.Description,
            p.DescriptionAr,
            p.Tier,
            p.Status,
            p.Scope,
            p.IconUrl,
            p.ColorHue,
            p.ColorChroma,
            p.WorkspaceKey,
            p.ManifestJson,
            p.BaseUrl,
            p.FrontendUrl,
            p.CreatedAt
        )).ToList();
        return Result.Success(result);
    }
}

/// <summary>
/// Handles retrieval of full plugin definition details by ID.
/// Returns 404 if the plugin definition does not exist.
/// </summary>
public class GetPluginDetailsQueryHandler(
    IPluginDefinitionRepository pluginRepo
) : IRequestHandler<GetPluginDetailsQuery, Result<PluginDefinitionResponse>>
{
    public async Task<Result<PluginDefinitionResponse>> Handle(GetPluginDetailsQuery request, CancellationToken ct)
    {
        var plugin = await pluginRepo.GetByIdAsync(request.PluginDefinitionId, ct);
        if (plugin is null)
            return Result.Failure<PluginDefinitionResponse>(Error.NotFound("Plugin not found"));

        var response = new PluginDefinitionResponse(
            plugin.Id,
            plugin.Key,
            plugin.Name,
            plugin.NameAr,
            plugin.Description,
            plugin.DescriptionAr,
            plugin.Tier,
            plugin.Status,
            plugin.Scope,
            plugin.IconUrl,
            plugin.ColorHue,
            plugin.ColorChroma,
            plugin.WorkspaceKey,
            plugin.ManifestJson,
            plugin.BaseUrl,
            plugin.FrontendUrl,
            plugin.CreatedAt
        );
        return Result.Success(response);
    }
}

/// <summary>
/// Handles paginated retrieval of plugin execution logs.
/// Validates tenant ownership of the installation before returning logs.
/// Maps domain entities to PluginExecutionLogResponse DTOs to prevent entity leakage.
/// </summary>
public class GetPluginExecutionLogsQueryHandler(
    IPluginInstallationRepository installationRepo,
    IPluginExecutionLogRepository logRepo
) : IRequestHandler<GetPluginExecutionLogsQuery, Result<PagedResult<PluginExecutionLogResponse>>>
{
    public async Task<Result<PagedResult<PluginExecutionLogResponse>>> Handle(GetPluginExecutionLogsQuery request, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (installation is null || installation.TenantId != request.TenantId)
            return Result.Failure<PagedResult<PluginExecutionLogResponse>>(Error.NotFound("Installation not found"));

        var logs = await logRepo.GetByInstallationAsync(request.InstallationId, request.Page, request.PageSize, ct);
        var total = await logRepo.CountTotalAsync(request.InstallationId, ct);

        // Map domain entities to DTOs to prevent entity leakage through the API
        var dtos = logs.Select(log => new PluginExecutionLogResponse(
            log.Id,
            log.PluginInstallationId,
            log.TenantId,
            log.Endpoint,
            log.HttpMethod,
            log.HttpStatusCode,
            log.DurationMs,
            log.IsSuccess,
            log.ErrorMessage,
            log.ExecutedAt
        )).ToList();

        return Result.Success(new PagedResult<PluginExecutionLogResponse>(dtos, total, request.Page, request.PageSize));
    }
}

/// <summary>
/// Handles retrieval of plugin data store entries filtered by namespace.
/// Validates tenant ownership of the installation before returning data.
/// </summary>
public class GetPluginDataStoreQueryHandler(
    IPluginInstallationRepository installationRepo,
    IPluginDataStoreRepository dataStoreRepo
) : IRequestHandler<GetPluginDataStoreQuery, Result<List<PluginDataEntryResponse>>>
{
    public async Task<Result<List<PluginDataEntryResponse>>> Handle(GetPluginDataStoreQuery request, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (installation is null || installation.TenantId != request.TenantId)
            return Result.Failure<List<PluginDataEntryResponse>>(Error.NotFound("Installation not found"));

        var entries = await dataStoreRepo.GetByNamespaceAsync(request.InstallationId, request.Namespace, ct);
        var result = entries.Select(e => new PluginDataEntryResponse(
            e.Id,
            e.Namespace,
            e.Key,
            e.ValueJson,
            e.ValueSizeBytes,
            e.CreatedAt
        )).ToList();
        return Result.Success(result);
    }
}
