using API.Extensions;
using API.Filters;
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
/// ContactPoint management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/contact-points")]
[BelongsToModule("Contacts")]
[Tags("Contacts")]
[Resource("contact-points")]
[Authorize]
[EnableRateLimiting("per-user")]
public class ContactPointsController : ControllerBase
{
    private const int MaxEncryptedReferenceLength = 128;
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _localizer;

    public ContactPointsController(
        ISender mediator,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
        _localizer = localizer;
    }

    /// <summary>
    /// Get paginated list of contactPoints
    /// </summary>
    [HttpGet]
    [PermissionRequired("contact-points.view")]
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
            if (!TryDecryptContactId(contactId, out var pid))
            {
                return this.ErrorResult(
                    Error.NotFound(ErrorCodes.InvalidId, "Contact ID is invalid.")
                );
            }
            decryptedPartyId = pid;
        }

        var query = new GetContactPointsQuery(page, pageSize, search, decryptedPartyId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get contactPoint by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("contact-points.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        if (!TryDecryptRouteId(id, out var contactPointId))
        {
            return InvalidContactPointId();
        }

        var query = new GetContactPointByIdQuery(contactPointId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new contactPoint
    /// </summary>
    [HttpPost]
    [PermissionRequired("contact-points.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateContactPointRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryDecryptContactId(request.ContactId, out var contactId))
        {
            return this.ErrorResult(Error.NotFound(ErrorCodes.InvalidId, "Contact ID is invalid."));
        }

        var command = new CreateContactPointCommand(
            contactId,
            request.Type,
            request.Value,
            request.IsPrimary
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var encryptedId = _idEncryption.Encrypt(result.Value);
        return this.ToIdempotentCreatedAtActionResult(
            result,
            nameof(GetById),
            new { id = encryptedId },
            new { id = encryptedId }
        );
    }

    /// <summary>
    /// Update an existing contactPoint
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("contact-points.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateContactPointRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryDecryptRouteId(id, out var contactPointId))
        {
            return InvalidContactPointId();
        }

        if (!TryDecryptContactId(request.ContactId, out var contactId))
        {
            return this.ErrorResult(Error.NotFound(ErrorCodes.InvalidId, "Contact ID is invalid."));
        }

        var command = new UpdateContactPointCommand(
            contactPointId,
            contactId,
            request.Type,
            request.Value,
            request.IsPrimary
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
    /// Delete a contactPoint (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("contact-points.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        if (!TryDecryptRouteId(id, out var contactPointId))
        {
            return InvalidContactPointId();
        }

        var command = new DeleteContactPointCommand(contactPointId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    private bool TryDecryptContactId(string? token, out Guid contactId)
    {
        var decrypted =
            string.IsNullOrWhiteSpace(token) || token.Length > MaxEncryptedReferenceLength
                ? null
                : _idEncryption.TryDecrypt(token);
        contactId = decrypted.GetValueOrDefault();
        return decrypted.HasValue && contactId != Guid.Empty;
    }

    private bool TryDecryptRouteId(string? token, out Guid id)
    {
        var decrypted =
            string.IsNullOrWhiteSpace(token) || token.Length > MaxEncryptedReferenceLength
                ? null
                : _idEncryption.TryDecrypt(token);
        id = decrypted.GetValueOrDefault();
        return decrypted.HasValue && id != Guid.Empty;
    }

    private IActionResult InvalidContactPointId() =>
        this.ErrorResult(
            Error.NotFound(
                ErrorCodes.InvalidId,
                _localizer["entity.invalidId", new { entity = _localizer.Entity("contactPoint") }]
            )
        );
}
