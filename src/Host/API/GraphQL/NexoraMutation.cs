using Core.Application.Abstractions.Plugins;
using Core.Application.Abstractions.Reports;
using Core.Application.Abstractions.Workflows;
using Core.Application.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Entities.Workflows;
using Core.Domain.Enums;
using HotChocolate;
using HotChocolate.Authorization;

namespace API.GraphQL;

/// <summary>
/// Root GraphQL Mutation type — write operations for the NEXORA ecosystem.
/// All mutations require authentication and appropriate permissions.
/// </summary>
public class NexoraMutation
{
    // ────────────────────────────────────────────
    // Plugin Mutations
    // ────────────────────────────────────────────

    /// <summary>Enable a plugin.</summary>
    [Authorize]
    [GraphQLDescription("Enable an installed plugin.")]
    public async Task<InstalledPlugin?> EnablePlugin(
        [Service] IPluginRegistry registry,
        Guid pluginId,
        CancellationToken ct = default)
    {
        await registry.EnableAsync(pluginId, ct);
        return await registry.GetByIdAsync(pluginId, ct);
    }

    /// <summary>Disable a plugin.</summary>
    [Authorize]
    [GraphQLDescription("Disable an installed plugin.")]
    public async Task<InstalledPlugin?> DisablePlugin(
        [Service] IPluginRegistry registry,
        Guid pluginId,
        CancellationToken ct = default)
    {
        await registry.DisableAsync(pluginId, ct);
        return await registry.GetByIdAsync(pluginId, ct);
    }

    /// <summary>Uninstall a plugin.</summary>
    [Authorize]
    [GraphQLDescription("Uninstall a plugin from the tenant.")]
    public async Task<bool> UninstallPlugin(
        [Service] IPluginRegistry registry,
        Guid pluginId,
        CancellationToken ct = default)
    {
        await registry.UninstallAsync(pluginId, ct);
        return true;
    }

    // ────────────────────────────────────────────
    // Workflow Mutations
    // ────────────────────────────────────────────

    /// <summary>Start a new workflow instance.</summary>
    [Authorize]
    [GraphQLDescription("Start a new workflow instance from a definition.")]
    public async Task<WorkflowInstance> StartWorkflow(
        [Service] IWorkflowEngine engine,
        Guid definitionId,
        string contextJson = "{}",
        Guid? triggeredById = null,
        CancellationToken ct = default)
    {
        return await engine.StartAsync(definitionId, contextJson, triggeredById, ct);
    }

    /// <summary>Approve the current step of a workflow.</summary>
    [Authorize]
    [GraphQLDescription("Approve the current approval step in a workflow.")]
    public async Task<WorkflowInstance> ApproveWorkflowStep(
        [Service] IWorkflowEngine engine,
        Guid instanceId,
        Guid approverId,
        string? comment = null,
        CancellationToken ct = default)
    {
        return await engine.ApproveStepAsync(instanceId, approverId, comment, ct);
    }

    /// <summary>Reject the current step of a workflow.</summary>
    [Authorize]
    [GraphQLDescription("Reject the current approval step in a workflow.")]
    public async Task<WorkflowInstance> RejectWorkflowStep(
        [Service] IWorkflowEngine engine,
        Guid instanceId,
        Guid approverId,
        string? comment = null,
        CancellationToken ct = default)
    {
        return await engine.RejectStepAsync(instanceId, approverId, comment, ct);
    }

    /// <summary>Cancel a running workflow instance.</summary>
    [Authorize]
    [GraphQLDescription("Cancel a running or paused workflow instance.")]
    public async Task<bool> CancelWorkflow(
        [Service] IWorkflowEngine engine,
        Guid instanceId,
        string? reason = null,
        CancellationToken ct = default)
    {
        await engine.CancelAsync(instanceId, reason, ct);
        return true;
    }

    // ────────────────────────────────────────────
    // Report Mutations
    // ────────────────────────────────────────────

    /// <summary>Execute a report and return results.</summary>
    [Authorize]
    [GraphQLDescription("Execute a report definition and return JSON results.")]
    public async Task<ReportExecutionResult> ExecuteReport(
        [Service] IReportEngine engine,
        string definitionJson,
        Guid? tenantId = null,
        CancellationToken ct = default)
    {
        return await engine.ExecuteAsync(definitionJson, tenantId, ct);
    }

    // ────────────────────────────────────────────
    // Bulk Operation Mutations
    // ────────────────────────────────────────────

    /// <summary>Cancel a running bulk operation.</summary>
    [Authorize]
    [GraphQLDescription("Cancel a queued or running bulk operation.")]
    public async Task<bool> CancelBulkOperation(
        [Service] IBulkOperationService bulkService,
        Guid operationId,
        CancellationToken ct = default)
    {
        await bulkService.CancelAsync(operationId, ct);
        return true;
    }
}
