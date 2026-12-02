using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PartyKernel.Application.Commands;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Queries;

namespace API.Controllers;

/// <summary>
/// MergeCandidate management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("PartyKernel")]
[API.Filters.Resource("merge-candidates")]
[Authorize]
[EnableRateLimiting("per-user")]
public class MergeCandidatesController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public MergeCandidatesController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Get paginated list of mergeCandidates
    /// </summary>
    [HttpGet]
    [PermissionRequired("merge-candidates.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? partyId = null,
        CancellationToken ct = default
    )
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        Guid? decryptedPartyId = null;
        if (!string.IsNullOrWhiteSpace(partyId))
        {
            if (!TryDecryptId(partyId, out var pid))
            {
                return this.ErrorResult(
                    Error.NotFound(ErrorCodes.InvalidId, "Party ID is invalid.")
                );
            }
            decryptedPartyId = pid;
        }

        var query = new GetMergeCandidatesQuery(page, pageSize, search, decryptedPartyId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get mergeCandidate by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("merge-candidates.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        if (!TryDecryptId(id, out var entityId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "MergeCandidate ID is invalid.")
            );
        }

        var query = new GetMergeCandidateByIdQuery(entityId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new mergeCandidate
    /// </summary>
    [HttpPost]
    [PermissionRequired("merge-candidates.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateMergeCandidateRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryDecryptId(request.PrimaryPartyId, out var primaryPartyId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Primary Party ID is invalid.")
            );
        }

        if (!TryDecryptId(request.DuplicatePartyId, out var duplicatePartyId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Duplicate Party ID is invalid.")
            );
        }

        var command = new CreateMergeCandidateCommand(
            primaryPartyId,
            duplicatePartyId,
            request.Status,
            request.MatchScore,
            request.Reason
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var encryptedId = _idEncryption.Encrypt(result.Value);
        return CreatedAtAction(nameof(GetById), new { id = encryptedId }, new { id = encryptedId });
    }

    /// <summary>
    /// Update an existing mergeCandidate
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("merge-candidates.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateMergeCandidateRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryDecryptId(id, out var entityId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "MergeCandidate ID is invalid.")
            );
        }

        if (!TryDecryptId(request.PrimaryPartyId, out var primaryPartyId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Primary Party ID is invalid.")
            );
        }

        if (!TryDecryptId(request.DuplicatePartyId, out var duplicatePartyId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Duplicate Party ID is invalid.")
            );
        }

        var command = new UpdateMergeCandidateCommand(
            entityId,
            primaryPartyId,
            duplicatePartyId,
            request.Status,
            request.MatchScore,
            request.Reason
        )
        {
            RowVersion = request.RowVersion,
        };
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Delete a mergeCandidate (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("merge-candidates.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        if (!TryDecryptId(id, out var entityId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "MergeCandidate ID is invalid.")
            );
        }

        var command = new DeleteMergeCandidateCommand(entityId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    private bool TryDecryptId(string? token, out Guid partyId)
    {
        var decrypted =
            string.IsNullOrWhiteSpace(token) || token.Length > 2048 || Guid.TryParse(token, out _)
                ? null
                : _idEncryption.TryDecrypt(token);
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
        {
            partyId = decrypted.Value;
            return true;
        }

        partyId = Guid.Empty;
        return false;
    }
}
