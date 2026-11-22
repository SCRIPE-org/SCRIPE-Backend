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
/// PartyPerson management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("PartyKernel")]
[API.Filters.Resource("party-people")]
[Authorize]
[EnableRateLimiting("per-user")]
public class PartyPeopleController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public PartyPeopleController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Get paginated list of partyPeople
    /// </summary>
    [HttpGet]
    [PermissionRequired("party-people.view")]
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
            if (!TryDecryptRouteId(partyId, out var pid))
            {
                return this.ErrorResult(
                    Error.NotFound(ErrorCodes.InvalidId, "Party ID is invalid.")
                );
            }
            decryptedPartyId = pid;
        }

        var query = new GetPartyPeopleQuery(page, pageSize, search, decryptedPartyId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get partyPerson by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("party-people.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        if (!TryDecryptRouteId(id, out var entityId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Party Person ID is invalid.")
            );
        }

        var query = new GetPartyPersonByIdQuery(entityId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new partyPerson
    /// </summary>
    [HttpPost]
    [PermissionRequired("party-people.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreatePartyPersonRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryDecryptPartyId(request.PartyId, out var partyId))
        {
            return this.ErrorResult(Error.NotFound(ErrorCodes.InvalidId, "Party ID is invalid."));
        }

        var command = new CreatePartyPersonCommand(
            partyId,
            request.FirstName,
            request.LastName,
            request.DateOfBirth,
            request.IsMinor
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
    /// Update an existing partyPerson
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("party-people.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdatePartyPersonRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryDecryptRouteId(id, out var entityId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Party Person ID is invalid.")
            );
        }

        if (!TryDecryptPartyId(request.PartyId, out var partyId))
        {
            return this.ErrorResult(Error.NotFound(ErrorCodes.InvalidId, "Party ID is invalid."));
        }

        var command = new UpdatePartyPersonCommand(
            entityId,
            partyId,
            request.FirstName,
            request.LastName,
            request.DateOfBirth,
            request.IsMinor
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
    /// Delete a partyPerson (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("party-people.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        if (!TryDecryptRouteId(id, out var entityId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Party Person ID is invalid.")
            );
        }

        var command = new DeletePartyPersonCommand(entityId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    private bool TryDecryptRouteId(string? token, out Guid id)
    {
        var decrypted =
            string.IsNullOrWhiteSpace(token) || token.Length > 128
                ? null
                : _idEncryption.TryDecrypt(token);
        id = decrypted.GetValueOrDefault();
        return decrypted.HasValue && id != Guid.Empty;
    }

    private bool TryDecryptPartyId(string? token, out Guid partyId)
    {
        var decrypted = string.IsNullOrWhiteSpace(token) ? null : _idEncryption.TryDecrypt(token);
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
        {
            partyId = decrypted.Value;
            return true;
        }

        partyId = Guid.Empty;
        return false;
    }
}
