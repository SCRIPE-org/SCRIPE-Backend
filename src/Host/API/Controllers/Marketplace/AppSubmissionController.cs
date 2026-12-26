using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Marketplace.Application.Commands;
using Marketplace.Application.DTOs;
using Marketplace.Application.Queries;
using Marketplace.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.Marketplace;

/// <summary>
/// App Submissions — Submit apps for review and manage the approval workflow.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/marketplace/submissions")]
[Authorize]
[BelongsToModule("Marketplace")]
[EnableRateLimiting("per-user")]
public class AppSubmissionController(ISender mediator, IIdEncryptionService idEncryption)
    : ControllerBase
{
    /// <summary>List all submissions with optional status filter</summary>
    [HttpGet]
    [PermissionRequired("appsubmissions.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] SubmissionStatus? status = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new GetAppSubmissionsQuery(page, Math.Min(pageSize, 100), status),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get a specific submission with review task details</summary>
    [HttpGet("{id}")]
    [PermissionRequired("appsubmissions.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.NotFoundError("Invalid submission ID.");
        var result = await mediator.Send(new GetAppSubmissionByIdQuery(decryptedId.Value), ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return Ok(result.Value);
    }

    /// <summary>Submit an app listing for review</summary>
    [HttpPost]
    [PermissionRequired("appsubmissions.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Submit(
        [FromBody] CreateAppSubmissionRequest request,
        CancellationToken ct
    )
    {
        var decryptedListingId = idEncryption.TryDecrypt(request.AppListingId);
        var decryptedVersionId = idEncryption.TryDecrypt(request.PluginVersionId);
        if (
            decryptedListingId is null
            || decryptedListingId == Guid.Empty
            || decryptedVersionId is null
            || decryptedVersionId == Guid.Empty
        )
            return this.BadRequestError("Invalid app listing or plugin version ID.");

        var command = new SubmitAppForReviewCommand(
            decryptedListingId.Value,
            decryptedVersionId.Value,
            request.ManifestJson
        );
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        var encryptedId = idEncryption.Encrypt(result.Value);
        return Created($"api/v1/marketplace/submissions/{encryptedId}", new { id = encryptedId });
    }

    /// <summary>Approve a pending submission (auto-publishes the listing)</summary>
    [HttpPost("{id}/approve")]
    [Authorize(Policy = "PlatformAdminPolicy")]
    [PermissionRequired("appsubmissions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Approve(
        string id,
        [FromBody] ReviewSubmissionRequest request,
        CancellationToken ct
    )
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid submission ID.");
        var result = await mediator.Send(
            new ApproveSubmissionCommand(decryptedId.Value, request.Feedback),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>Reject a pending submission with mandatory feedback</summary>
    [HttpPost("{id}/reject")]
    [Authorize(Policy = "PlatformAdminPolicy")]
    [PermissionRequired("appsubmissions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Reject(
        string id,
        [FromBody] ReviewSubmissionRequest request,
        CancellationToken ct
    )
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid submission ID.");
        var result = await mediator.Send(
            new RejectSubmissionCommand(decryptedId.Value, request.Feedback),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>Request revisions on a submission with specific feedback</summary>
    [HttpPost("{id}/request-revisions")]
    [Authorize(Policy = "PlatformAdminPolicy")]
    [PermissionRequired("appsubmissions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RequestRevisions(
        string id,
        [FromBody] ReviewSubmissionRequest request,
        CancellationToken ct
    )
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid submission ID.");
        var result = await mediator.Send(
            new RequestRevisionsCommand(decryptedId.Value, request.Feedback),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }
}
