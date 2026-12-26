using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Contacts.Application.Commands;
using Contacts.Application.DTOs;
using Contacts.Application.Queries;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.Contacts;

/// <summary>
/// ContactMergeCandidate management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/merge-candidates")]
[BelongsToModule("Contacts")]
[Tags("Contacts")]
[API.Filters.Resource("merge-candidates")]
[Authorize]
[EnableRateLimiting("per-user")]
public class MergeCandidatesController : ControllerBase
{
    private readonly ISender _mediator;

    public MergeCandidatesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of contactMergeCandidates
    /// </summary>
    [HttpGet]
    [PermissionRequired("merge-candidates.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? contactId = null,
        CancellationToken ct = default
    )
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        var query = new GetMergeCandidatesQuery(page, pageSize, search, contactId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get contactMergeCandidate by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("merge-candidates.view")]
    public async Task<IActionResult> GetById(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var query = new GetMergeCandidateByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new contactMergeCandidate
    /// </summary>
    [HttpPost]
    [PermissionRequired("merge-candidates.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateMergeCandidateRequest request,
        CancellationToken ct = default
    )
    {
        var command = new MergeCandidateCreateWireCommand(
            request.PrimaryContactId,
            request.DuplicateContactId,
            request.Status,
            request.MatchScore,
            request.Reason
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var encryptedId = result.Value;
        return CreatedAtAction(nameof(GetById), new { id = encryptedId }, new { id = encryptedId });
    }

    /// <summary>
    /// Update an existing contactMergeCandidate
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("merge-candidates.update")]
    public async Task<IActionResult> Update(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] UpdateMergeCandidateRequest request,
        CancellationToken ct = default
    )
    {
        var command = new MergeCandidateUpdateWireCommand(
            id,
            request.PrimaryContactId,
            request.DuplicateContactId,
            request.Status,
            request.MatchScore,
            request.Reason,
            request.RowVersion
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete a contactMergeCandidate (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("merge-candidates.delete")]
    public async Task<IActionResult> Delete(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var command = new DeleteMergeCandidateCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
