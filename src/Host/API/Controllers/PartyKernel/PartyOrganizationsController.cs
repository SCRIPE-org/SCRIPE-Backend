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
/// PartyOrganization management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("PartyKernel")]
[Authorize]
[EnableRateLimiting("per-user")]
[API.Filters.Resource("party-organizations")]
public class PartyOrganizationsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public PartyOrganizationsController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Get paginated list of partyOrganizations
    /// </summary>
    [HttpGet]
    [PermissionRequired("party-organizations.view")]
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

        var query = new GetPartyOrganizationsQuery(page, pageSize, search, decryptedPartyId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get partyOrganization by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("party-organizations.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        if (!TryDecryptRouteId(id, out var entityId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Party Organization ID is invalid.")
            );
        }

        var query = new GetPartyOrganizationByIdQuery(entityId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new partyOrganization
    /// </summary>
    [HttpPost]
    [PermissionRequired("party-organizations.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreatePartyOrganizationRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryDecryptPartyId(request.PartyId, out var partyId))
        {
            return this.ErrorResult(Error.NotFound(ErrorCodes.InvalidId, "Party ID is invalid."));
        }

        var command = new CreatePartyOrganizationCommand(partyId, request.LegalName, request.TaxId);
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var encryptedId = _idEncryption.Encrypt(result.Value);
        return CreatedAtAction(nameof(GetById), new { id = encryptedId }, new { id = encryptedId });
    }

    /// <summary>
    /// Update an existing partyOrganization
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("party-organizations.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdatePartyOrganizationRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryDecryptRouteId(id, out var entityId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Party Organization ID is invalid.")
            );
        }

        if (!TryDecryptPartyId(request.PartyId, out var partyId))
        {
            return this.ErrorResult(Error.NotFound(ErrorCodes.InvalidId, "Party ID is invalid."));
        }

        var command = new UpdatePartyOrganizationCommand(
            entityId,
            partyId,
            request.LegalName,
            request.TaxId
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
    /// Delete a partyOrganization (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("party-organizations.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        if (!TryDecryptRouteId(id, out var entityId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Party Organization ID is invalid.")
            );
        }

        var command = new DeletePartyOrganizationCommand(entityId);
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
