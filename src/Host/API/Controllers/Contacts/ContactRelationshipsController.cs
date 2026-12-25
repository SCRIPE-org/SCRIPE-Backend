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
using Contacts.Application.Commands;
using Contacts.Application.DTOs;
using Contacts.Application.Queries;

namespace API.Controllers.Contacts;

/// <summary>
/// ContactRelationship management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/contact-relationships")]
[BelongsToModule("Contacts")]
[Tags("Contacts")]
[API.Filters.Resource("contact-relationships")]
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
    /// Get paginated list of contactRelationships
    /// </summary>
    [HttpGet]
    [PermissionRequired("contact-relationships.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? contactId = null,
        CancellationToken ct = default
    )
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        Guid? decryptedPartyId = null;
        if (!string.IsNullOrWhiteSpace(contactId))
        {
            if (!TryDecryptId(contactId, out var pid))
            {
                return this.ErrorResult(
                    Error.NotFound(ErrorCodes.InvalidId, "Contact ID is invalid.")
                );
            }
            decryptedPartyId = pid;
        }

        var query = new GetPartyRelationshipsQuery(page, pageSize, search, decryptedPartyId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get contactRelationship by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("contact-relationships.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        if (!TryDecryptId(id, out var entityId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "ContactRelationship ID is invalid.")
            );
        }

        var query = new GetPartyRelationshipByIdQuery(entityId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new contactRelationship
    /// </summary>
    [HttpPost]
    [PermissionRequired("contact-relationships.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreatePartyRelationshipRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryDecryptId(request.SourceContactId, out var sourceContactId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Source Contact ID is invalid.")
            );
        }

        if (!TryDecryptId(request.TargetContactId, out var targetContactId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Target Contact ID is invalid.")
            );
        }

        var command = new CreatePartyRelationshipCommand(
            sourceContactId,
            targetContactId,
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
    /// Update an existing contactRelationship
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("contact-relationships.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdatePartyRelationshipRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryDecryptId(id, out var entityId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "ContactRelationship ID is invalid.")
            );
        }

        if (!TryDecryptId(request.SourceContactId, out var sourceContactId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Source Contact ID is invalid.")
            );
        }

        if (!TryDecryptId(request.TargetContactId, out var targetContactId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Target Contact ID is invalid.")
            );
        }

        var command = new UpdatePartyRelationshipCommand(
            entityId,
            sourceContactId,
            targetContactId,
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
    /// Delete a contactRelationship (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("contact-relationships.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        if (!TryDecryptId(id, out var entityId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "ContactRelationship ID is invalid.")
            );
        }

        var command = new DeletePartyRelationshipCommand(entityId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    private bool TryDecryptId(string? token, out Guid contactId)
    {
        var decrypted =
            string.IsNullOrWhiteSpace(token) || token.Length > 2048 || Guid.TryParse(token, out _)
                ? null
                : _idEncryption.TryDecrypt(token);
        contactId = decrypted.GetValueOrDefault();
        return decrypted.HasValue && contactId != Guid.Empty;
    }
}
