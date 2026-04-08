using Core.Application.Abstractions.Plugins;
using Core.Application.Abstractions.Reports;
using Core.Application.Abstractions.Workflows;
using Core.Application.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Entities.Reports;
using Core.Domain.Entities.Workflows;
using Core.Domain.Enums;
using HotChocolate;
using HotChocolate.Authorization;
using HotChocolate.Types;

namespace API.GraphQL;

/// <summary>
/// Root GraphQL Query type — read operations for the NEXORA ecosystem.
/// All queries require authentication and respect tenant scoping.
/// </summary>
public class NexoraQuery
{
    // ────────────────────────────────────────────
    // Plugins
    // ────────────────────────────────────────────

    /// <summary>Get all installed plugins for the current tenant.</summary>
    [Authorize]
    [GraphQLDescription("List all installed plugins.")]
    public async Task<IEnumerable<InstalledPlugin>> GetPlugins(
        [Service] IPluginRegistry registry,
        Guid? tenantId = null,
        CancellationToken ct = default)
    {
        return await registry.ListAsync(tenantId, ct);
    }

    /// <summary>Get a specific plugin by ID.</summary>
    [Authorize]
    [GraphQLDescription("Get a plugin by its database ID.")]
    public async Task<InstalledPlugin?> GetPlugin(
        [Service] IPluginRegistry registry,
        Guid id,
        CancellationToken ct = default)
    {
        return await registry.GetByIdAsync(id, ct);
    }

    // ────────────────────────────────────────────
    // Workflows
    // ────────────────────────────────────────────

    /// <summary>Get a workflow instance by ID.</summary>
    [Authorize]
    [GraphQLDescription("Get workflow instance details.")]
    public async Task<WorkflowInstance?> GetWorkflowInstance(
        [Service] IWorkflowEngine engine,
        Guid instanceId,
        CancellationToken ct = default)
    {
        return await engine.GetInstanceAsync(instanceId, ct);
    }

    /// <summary>List instances for a workflow definition.</summary>
    [Authorize]
    [GraphQLDescription("List workflow instances for a definition.")]
    public async Task<IEnumerable<WorkflowInstance>> GetWorkflowInstances(
        [Service] IWorkflowEngine engine,
        Guid definitionId,
        WorkflowStatus? status = null,
        CancellationToken ct = default)
    {
        return await engine.ListInstancesAsync(definitionId, status, ct);
    }

    // ────────────────────────────────────────────
    // Reports
    // ────────────────────────────────────────────

    /// <summary>Get all available data sources for the report builder.</summary>
    [Authorize]
    [GraphQLDescription("List available report data sources and their metadata.")]
    public IReadOnlyList<DataSourceInfo> GetDataSources(
        [Service] IReportEngine engine)
    {
        return engine.GetDataSources();
    }

    /// <summary>Get queryable fields for a specific data source.</summary>
    [Authorize]
    [GraphQLDescription("Get fields available for querying in a data source.")]
    public IReadOnlyList<DataSourceField> GetDataSourceFields(
        [Service] IReportEngine engine,
        string dataSource)
    {
        return engine.GetFields(dataSource);
    }

    // ────────────────────────────────────────────
    // Bulk Operations
    // ────────────────────────────────────────────

    /// <summary>Get progress for a bulk operation.</summary>
    [Authorize]
    [GraphQLDescription("Get real-time progress of a bulk operation.")]
    public async Task<BulkOperation?> GetBulkOperation(
        [Service] IBulkOperationService bulkService,
        Guid operationId,
        CancellationToken ct = default)
    {
        return await bulkService.GetProgressAsync(operationId, ct);
    }

    /// <summary>List bulk operations with optional filters.</summary>
    [Authorize]
    [GraphQLDescription("List bulk operations for the current tenant.")]
    public async Task<IEnumerable<BulkOperation>> GetBulkOperations(
        [Service] IBulkOperationService bulkService,
        Guid? tenantId = null,
        BulkOperationStatus? status = null,
        CancellationToken ct = default)
    {
        return await bulkService.ListAsync(tenantId, status, ct);
    }
}
