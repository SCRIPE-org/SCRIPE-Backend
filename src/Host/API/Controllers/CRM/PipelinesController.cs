using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using CRM.Application.Commands.Pipelines;
using CRM.Application.DTOs.Pipelines;
using CRM.Application.Queries.Pipelines;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.CRM;

/// <summary>
/// CRM Pipeline configuration endpoints (EP-PIPELINES-GET / EP-PIPELINES-PUT).
/// Exactly one default pipeline per tenant with 5 canonical active stages (SCRIPE-746).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/crm/pipelines")]
[BelongsToModule("CRM")]
[Resource("crm.pipelines")]
[Authorize]
[EnableRateLimiting("per-user")]
public class PipelinesController : ControllerBase
{
    private readonly ISender _mediator;

    public PipelinesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Gets all Deal and Lead pipelines for the ambient tenant with relational stages, transitions, and rules.
    /// </summary>
    [HttpGet]
    [PermissionRequired("crm.pipelines.read")]
    public async Task<IActionResult> GetAllPipelines(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetAllPipelinesQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets canonical bilingual CRM Deal and Lead pipeline templates from the backend seed catalog.
    /// </summary>
    [HttpGet("templates")]
    [PermissionRequired("crm.pipelines.read")]
    [ProducesResponseType(typeof(IReadOnlyList<PipelineDefinitionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPipelineTemplates(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetPipelineTemplatesQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Creates or clones a Deal or Lead pipeline workflow.
    /// </summary>
    [HttpPost]
    [PermissionRequired("crm.pipelines.manage")]
    public async Task<IActionResult> CreatePipeline(
        [FromBody] CreatePipelineRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new CreatePipelineCommand(
            NameEn: request.NameEn,
            NameAr: request.NameAr,
            EntityType: request.EntityType,
            Code: request.Code,
            CloneFromIdOrCode: request.CloneFromIdOrCode,
            Stages: request.Stages,
            TransitionsJson: request.TransitionsJson,
            PropertiesJson: request.PropertiesJson,
            AccessMode: request.AccessMode
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Updates a specific pipeline workflow by ID or logical code.
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("crm.pipelines.manage")]
    public async Task<IActionResult> UpdatePipelineById(
        [FromRoute] string id,
        [FromBody] UpdatePipelineByIdRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new UpdatePipelineCommand(
            PipelineIdOrCode: id,
            NameEn: request.NameEn,
            NameAr: request.NameAr,
            Stages: request.Stages,
            ExpectedRowVersion: request.ExpectedRowVersion,
            TransitionsJson: request.TransitionsJson,
            PropertiesJson: request.PropertiesJson,
            EntityType: request.EntityType,
            IsActive: request.IsActive,
            AccessMode: request.AccessMode
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Activates a pipeline as the active default workflow for its entity type ("deal" or "lead").
    /// </summary>
    [HttpPost("{id}/activate")]
    [PermissionRequired("crm.pipelines.manage")]
    public async Task<IActionResult> ActivatePipeline(
        [FromRoute] string id,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new ActivatePipelineCommand(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Deletes a non-active pipeline workflow.
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("crm.pipelines.manage")]
    public async Task<IActionResult> DeletePipeline(
        [FromRoute] string id,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new DeletePipelineCommand(id), ct);
        return result.IsSuccess
            ? Ok(new { deleted = result.Value })
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Atomically migrates all Deal or Lead records from stageKey to replacementStageKey and removes stageKey from the pipeline.
    /// </summary>
    [HttpPost("{id}/stages/{stageKey}/replace")]
    [PermissionRequired("crm.pipelines.manage")]
    public async Task<IActionResult> ReplacePipelineStage(
        [FromRoute] string id,
        [FromRoute] string stageKey,
        [FromBody] ReplacePipelineStageRequestDto request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new ReplacePipelineStageCommand(id, stageKey, request.ReplacementStageKey),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets the tenant's single default commercial pipeline definition with all active stages.
    /// </summary>
    [HttpGet("default")]
    [PermissionRequired("crm.pipelines.read")]
    public async Task<IActionResult> GetDefaultPipeline(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetDefaultPipelineQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Updates the tenant's default commercial pipeline labels, stage properties, and ordering.
    /// Enforces RowVersion concurrency, Reorder Contact Protection, and durable idempotency.
    /// </summary>
    [HttpPut("default")]
    [PermissionRequired("crm.pipelines.manage")]
    public async Task<IActionResult> UpdateDefaultPipeline(
        [FromBody] UpdateDefaultPipelineRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateDefaultPipelineCommand(
            NameEn: request.NameEn,
            NameAr: request.NameAr,
            Stages: request.Stages,
            ExpectedRowVersion: request.ExpectedRowVersion,
            AllowDynamicStages: request.AllowDynamicStages,
            TransitionsJson: request.TransitionsJson
        );

        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Lists active user and team ACL entries for a CRM pipeline.
    /// </summary>
    [HttpGet("{id}/access")]
    [PermissionRequired("crm.pipelines.read")]
    [ProducesResponseType(typeof(IReadOnlyList<CrmPipelineAccessDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPipelineAccess(
        [FromRoute] string id,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetPipelineAccessQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Grants or updates a user or team's ACL entry on a CRM pipeline.
    /// </summary>
    [HttpPost("{id}/access")]
    [PermissionRequired("crm.pipelines.read")]
    [ProducesResponseType(typeof(CrmPipelineAccessDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpsertPipelineAccess(
        [FromRoute] string id,
        [FromBody] UpsertPipelineAccessRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new UpsertPipelineAccessCommand(
            PipelineIdOrCode: id,
            PrincipalKind: request.PrincipalKind,
            PrincipalId: request.PrincipalId,
            AccessLevel: request.AccessLevel,
            ExpiresAtUtc: request.ExpiresAtUtc
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Revokes an active ACL entry on a CRM pipeline.
    /// </summary>
    [HttpDelete("{id}/access/{accessEntryId}")]
    [PermissionRequired("crm.pipelines.read")]
    public async Task<IActionResult> RevokePipelineAccess(
        [FromRoute] string id,
        [FromRoute] string accessEntryId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new RevokePipelineAccessCommand(id, accessEntryId), ct);
        return result.IsSuccess
            ? Ok(new { revoked = result.Value })
            : this.ErrorResult(result.Error);
    }
}
