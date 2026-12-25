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
using Contacts.Application.Commands;
using Contacts.Application.DTOs;
using Contacts.Application.Queries;

namespace API.Controllers.Contacts;

/// <summary>
/// ContactRole management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/contact-roles")]
[BelongsToModule("Contacts")]
[Tags("Contacts")]
[API.Filters.Resource("contact-roles")]
[Authorize]
[EnableRateLimiting("per-user")]
public class PartyRolesController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public PartyRolesController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Get paginated list of contactRoles
    /// </summary>
    [HttpGet]
    [PermissionRequired("contact-roles.view")]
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

        var query = new GetPartyRolesQuery(page, pageSize, search, decryptedPartyId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get contactRole by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("contact-roles.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        if (!TryDecryptId(id, out var entityId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "ContactRole ID is invalid.")
            );
        }

        var query = new GetPartyRoleByIdQuery(entityId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new contactRole
    /// </summary>
    [HttpPost]
    [PermissionRequired("contact-roles.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreatePartyRoleRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryDecryptId(request.ContactId, out var contactId))
        {
            return this.ErrorResult(Error.NotFound(ErrorCodes.InvalidId, "Contact ID is invalid."));
        }

        var command = new CreatePartyRoleCommand(
            contactId,
            request.RoleType,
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
    /// Update an existing contactRole
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("contact-roles.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdatePartyRoleRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryDecryptId(id, out var entityId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "ContactRole ID is invalid.")
            );
        }

        if (!TryDecryptId(request.ContactId, out var contactId))
        {
            return this.ErrorResult(Error.NotFound(ErrorCodes.InvalidId, "Contact ID is invalid."));
        }

        var command = new UpdatePartyRoleCommand(
            entityId,
            contactId,
            request.RoleType,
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
    /// Delete a contactRole (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("contact-roles.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        if (!TryDecryptId(id, out var entityId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "ContactRole ID is invalid.")
            );
        }

        var command = new DeletePartyRoleCommand(entityId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    private bool TryDecryptId(string? token, out Guid contactId)
    {
        var decrypted =
            string.IsNullOrWhiteSpace(token) || token.Length > 2048 || Guid.TryParse(token, out _)
                ? null
                : _idEncryption.TryDecrypt(token);
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
        {
            contactId = decrypted.Value;
            return true;
        }

        contactId = Guid.Empty;
        return false;
    }
}
