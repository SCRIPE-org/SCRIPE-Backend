using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using CRM.Application.Pipelines.Commands;
using CRM.Application.Pipelines.DTOs;
using CRM.Application.Pipelines.Queries;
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
    /// Gets the tenant's single default commercial pipeline definition with all 5 active stages.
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
    /// Enforces RowVersion concurrency, immutable 5-stage set, Reorder Party Protection, and durable idempotency.
    /// </summary>
    [HttpPut("default")]
    [PermissionRequired("crm.pipelines.manage")]
    public async Task<IActionResult> UpdateDefaultPipeline(
        [FromBody] UpdateDefaultPipelineRequestDto request,
        CancellationToken ct = default)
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
}
