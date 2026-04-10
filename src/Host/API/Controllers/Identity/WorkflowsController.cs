using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Abstractions.Workflows;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Workflows controller — manages workflow definitions, instances, and approvals.
///
/// Permissions:
/// - workflows.view — view definitions and instances
/// - workflows.create — create new definitions
/// - workflows.update — update definitions
/// - workflows.delete — delete definitions
/// - workflows.approve — approve/reject approval steps
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[AdminOnly]
[BelongsToModule("Identity")]
public class WorkflowsController : ControllerBase
{
    private readonly IWorkflowEngine _engine;

    public WorkflowsController(IWorkflowEngine engine)
    {
        _engine = engine;
    }

    /// <summary>
    /// List all workflow definitions.
    /// </summary>
    [HttpGet]
    [PermissionRequired("workflows.view")]
    public async Task<IActionResult> ListDefinitions(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        var definitions = await _engine.ListDefinitionsAsync(search, ct);
        var paged = definitions.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Ok(new
        {
            items = paged.Select(d => new
            {
                d.Id,
                d.Name,
                d.Description,
                d.TriggerEvent,
                d.StepsJson,
                d.IsActive,
                d.CreatedAt,
                d.ModifiedAt,
            }),
            totalCount = definitions.Count(),
            page,
            pageSize,
        });
    }

    /// <summary>
    /// Get a workflow definition by ID.
    /// </summary>
    [HttpGet("{definitionId:guid}")]
    [PermissionRequired("workflows.view")]
    public async Task<IActionResult> GetDefinition(Guid definitionId, CancellationToken ct)
    {
        var def = await _engine.GetDefinitionAsync(definitionId, ct);
        if (def == null) return NotFound();
        return Ok(def);
    }

    /// <summary>
    /// Create a new workflow definition.
    /// </summary>
    [HttpPost]
    [PermissionRequired("workflows.create")]
    public async Task<IActionResult> CreateDefinition([FromBody] CreateWorkflowDefinitionRequest request, CancellationToken ct)
    {
        var def = await _engine.CreateDefinitionAsync(request.Name, request.Description, request.TriggerType, request.StepsJson, ct);
        return CreatedAtAction(nameof(GetDefinition), new { definitionId = def.Id },
            new { def.Id, def.Name, def.TriggerEvent });
    }

    /// <summary>
    /// Update an existing workflow definition.
    /// </summary>
    [HttpPut("{definitionId:guid}")]
    [PermissionRequired("workflows.update")]
    public async Task<IActionResult> UpdateDefinition(Guid definitionId, [FromBody] UpdateWorkflowDefinitionRequest request, CancellationToken ct)
    {
        var def = await _engine.UpdateDefinitionAsync(definitionId, request.Name, request.Description, request.IsActive, request.StepsJson, ct);
        if (def == null) return NotFound();
        return Ok(new { def.Id, def.Name, def.IsActive });
    }

    /// <summary>
    /// Delete a workflow definition.
    /// </summary>
    [HttpDelete("{definitionId:guid}")]
    [PermissionRequired("workflows.delete")]
    public async Task<IActionResult> DeleteDefinition(Guid definitionId, CancellationToken ct)
    {
        await _engine.DeleteDefinitionAsync(definitionId, ct);
        return NoContent();
    }

    /// <summary>
    /// List all workflow instances globally with pagination and filtering.
    /// </summary>
    [HttpGet("instances")]
    [PermissionRequired("workflows.view")]
    public async Task<IActionResult> ListAllInstances(
        [FromQuery] WorkflowStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        var instances = await _engine.ListAllInstancesAsync(status, ct);
        var paged = instances.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Ok(new
        {
            items = paged.Select(i => new
            {
                i.Id,
                i.WorkflowDefinitionId,
                i.Status,
                i.CurrentStepIndex,
                i.StartedAt,
                i.CompletedAt,
                i.TriggeredById,
            }),
            totalCount = instances.Count(),
            page,
            pageSize,
        });
    }

    /// <summary>
    /// Start a new workflow instance from a definition.
    /// </summary>
    [HttpPost("{definitionId:guid}/start")]
    [PermissionRequired("workflows.create")]
    public async Task<IActionResult> Start(Guid definitionId, [FromBody] StartWorkflowRequest request, CancellationToken ct)
    {
        var instance = await _engine.StartAsync(definitionId, request.ContextJson, request.TriggeredById, ct);
        return CreatedAtAction(nameof(GetInstance), new { instanceId = instance.Id },
            new { instance.Id, instance.Status, instance.CurrentStepIndex });
    }

    /// <summary>
    /// Get workflow instance details.
    /// </summary>
    [HttpGet("instances/{instanceId:guid}")]
    [PermissionRequired("workflows.view")]
    public async Task<IActionResult> GetInstance(Guid instanceId, CancellationToken ct)
    {
        var instance = await _engine.GetInstanceAsync(instanceId, ct);
        if (instance == null) return NotFound();
        return Ok(instance);
    }

    /// <summary>
    /// List instances for a workflow definition.
    /// </summary>
    [HttpGet("{definitionId:guid}/instances")]
    [PermissionRequired("workflows.view")]
    public async Task<IActionResult> ListInstances(Guid definitionId, [FromQuery] WorkflowStatus? status, CancellationToken ct)
    {
        var instances = await _engine.ListInstancesAsync(definitionId, status, ct);
        return Ok(instances.Select(i => new
        {
            i.Id,
            i.Status,
            i.CurrentStepIndex,
            i.StartedAt,
            i.CompletedAt,
            i.TriggeredById,
        }));
    }

    /// <summary>
    /// Advance a workflow instance to the next step.
    /// </summary>
    [HttpPost("instances/{instanceId:guid}/advance")]
    [PermissionRequired("workflows.update")]
    public async Task<IActionResult> Advance(Guid instanceId, CancellationToken ct)
    {
        var instance = await _engine.AdvanceAsync(instanceId, ct);
        return Ok(new { instance.Id, instance.Status, instance.CurrentStepIndex });
    }

    /// <summary>
    /// Approve the current approval step.
    /// </summary>
    [HttpPost("instances/{instanceId:guid}/approve")]
    [PermissionRequired("workflows.approve")]
    public async Task<IActionResult> Approve(Guid instanceId, [FromBody] ApprovalRequest request, CancellationToken ct)
    {
        var instance = await _engine.ApproveStepAsync(instanceId, request.ApproverId, request.Comment, ct);
        return Ok(new { instance.Id, instance.Status, instance.CurrentStepIndex });
    }

    /// <summary>
    /// Reject the current approval step.
    /// </summary>
    [HttpPost("instances/{instanceId:guid}/reject")]
    [PermissionRequired("workflows.approve")]
    public async Task<IActionResult> Reject(Guid instanceId, [FromBody] ApprovalRequest request, CancellationToken ct)
    {
        var instance = await _engine.RejectStepAsync(instanceId, request.ApproverId, request.Comment, ct);
        return Ok(new { instance.Id, instance.Status, instance.CurrentStepIndex });
    }

    /// <summary>
    /// Cancel a running workflow instance.
    /// </summary>
    [HttpPost("instances/{instanceId:guid}/cancel")]
    [PermissionRequired("workflows.delete")]
    public async Task<IActionResult> Cancel(Guid instanceId, [FromBody] CancelRequest? request, CancellationToken ct)
    {
        await _engine.CancelAsync(instanceId, request?.Reason, ct);
        return NoContent();
    }
}

public record StartWorkflowRequest(string ContextJson, Guid? TriggeredById);
public record ApprovalRequest(Guid ApproverId, string? Comment);
public record CancelRequest(string? Reason);
public record CreateWorkflowDefinitionRequest(string Name, string? Description, string TriggerType, string StepsJson);
public record UpdateWorkflowDefinitionRequest(string Name, string? Description, bool IsActive, string StepsJson);
