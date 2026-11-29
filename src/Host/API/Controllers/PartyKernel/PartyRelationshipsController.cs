using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PartyKernel.Application.Commands;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Queries;

namespace API.Controllers;

/// <summary>
/// PartyRelationship management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("PartyKernel")]
[API.Filters.Resource("party-relationships")]
[Authorize]
[EnableRateLimiting("per-user")]
public class PartyRelationshipsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public PartyRelationshipsController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Get paginated list of partyRelationships
    /// </summary>
    [HttpGet]
    [PermissionRequired("party-relationships.view")]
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

        var query = new GetPartyRelationshipsQuery(page, pageSize, search, decryptedPartyId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get partyRelationship by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("party-relationships.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        if (!TryDecryptId(id, out var entityId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "PartyRelationship ID is invalid.")
            );
        }

        var query = new GetPartyRelationshipByIdQuery(entityId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new partyRelationship
    /// </summary>
    [HttpPost]
    [PermissionRequired("party-relationships.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreatePartyRelationshipRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryDecryptId(request.SourcePartyId, out var sourcePartyId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Source Party ID is invalid.")
            );
        }

        if (!TryDecryptId(request.TargetPartyId, out var targetPartyId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Target Party ID is invalid.")
            );
        }

        var command = new CreatePartyRelationshipCommand(
            sourcePartyId,
            targetPartyId,
            request.RelationshipType,
            request.ValidFrom,
            request.ValidTo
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
    /// Update an existing partyRelationship
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("party-relationships.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdatePartyRelationshipRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryDecryptId(id, out var entityId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "PartyRelationship ID is invalid.")
            );
        }

        if (!TryDecryptId(request.SourcePartyId, out var sourcePartyId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Source Party ID is invalid.")
            );
        }

        if (!TryDecryptId(request.TargetPartyId, out var targetPartyId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Target Party ID is invalid.")
            );
        }

        var command = new UpdatePartyRelationshipCommand(
            entityId,
            sourcePartyId,
            targetPartyId,
            request.RelationshipType,
            request.ValidFrom,
            request.ValidTo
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
    /// Delete a partyRelationship (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("party-relationships.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        if (!TryDecryptId(id, out var entityId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "PartyRelationship ID is invalid.")
            );
        }

        var command = new DeletePartyRelationshipCommand(entityId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    private bool TryDecryptId(string? token, out Guid partyId)
    {
        var decrypted =
            string.IsNullOrWhiteSpace(token) || token.Length > 2048 || Guid.TryParse(token, out _)
                ? null
                : _idEncryption.TryDecrypt(token);
        partyId = decrypted.GetValueOrDefault();
        return decrypted.HasValue && partyId != Guid.Empty;
    }
}
