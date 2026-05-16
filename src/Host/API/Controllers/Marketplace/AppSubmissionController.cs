using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Marketplace.Application.Commands;
using Marketplace.Application.DTOs;
using Marketplace.Application.Queries;
using Marketplace.Domain.Enums;

namespace API.Controllers.Marketplace;

/// <summary>
/// Request DTOs for submission review actions
/// </summary>
public record ReviewSubmissionRequest(string Feedback);

/// <summary>
/// App Submissions — Submit apps for review and manage the approval workflow.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/marketplace/submissions")]
[Authorize]
[BelongsToModule("Marketplace")]
public class AppSubmissionController(ISender mediator) : ControllerBase
{
    /// <summary>List all submissions with optional status filter</summary>
    [HttpGet]
    [AdminOnly]
    [PermissionRequired("appsubmissions.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] SubmissionStatus? status = null,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(
            new GetAppSubmissionsQuery(page, Math.Min(pageSize, 100), status), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get a specific submission with review task details</summary>
    [HttpGet("{id:guid}")]
    [AdminOnly]
    [PermissionRequired("appsubmissions.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new GetAppSubmissionByIdQuery(id), ct);
        if (!result.IsSuccess) return NotFound(new { error = result.Error.Message });
        return Ok(result.Value);
    }

    /// <summary>Submit an app listing for review</summary>
    [HttpPost]
    [AdminOnly]
    [PermissionRequired("appsubmissions.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Submit([FromBody] CreateAppSubmissionRequest request, CancellationToken ct)
    {
        var command = new SubmitAppForReviewCommand(request.AppListingId, request.PluginVersionId);
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return Created($"api/v1/marketplace/submissions/{result.Value}", new { id = result.Value });
    }

    /// <summary>Approve a pending submission (auto-publishes the listing)</summary>
    [HttpPost("{id:guid}/approve")]
    [AdminOnly]
    [PermissionRequired("appsubmissions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Approve(Guid id, [FromBody] ReviewSubmissionRequest request, CancellationToken ct)
    {
        var result = await mediator.Send(new ApproveSubmissionCommand(id, request.Feedback), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Reject a pending submission with mandatory feedback</summary>
    [HttpPost("{id:guid}/reject")]
    [AdminOnly]
    [PermissionRequired("appsubmissions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Reject(Guid id, [FromBody] ReviewSubmissionRequest request, CancellationToken ct)
    {
        var result = await mediator.Send(new RejectSubmissionCommand(id, request.Feedback), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Request revisions on a submission with specific feedback</summary>
    [HttpPost("{id:guid}/request-revisions")]
    [AdminOnly]
    [PermissionRequired("appsubmissions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RequestRevisions(Guid id, [FromBody] ReviewSubmissionRequest request, CancellationToken ct)
    {
        var result = await mediator.Send(new RequestRevisionsCommand(id, request.Feedback), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }
}
