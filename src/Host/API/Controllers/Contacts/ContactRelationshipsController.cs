using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Contacts.Application.Commands;
using Contacts.Application.DTOs;
using Contacts.Application.Queries;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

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
public class ContactRelationshipsController : ControllerBase
{
    private readonly ISender _mediator;

    public ContactRelationshipsController(ISender mediator)
    {
        _mediator = mediator;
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
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? contactId = null,
        CancellationToken ct = default
    )
    {
        PaginationBounds.Normalize(ref page, ref pageSize);

        var query = new GetContactRelationshipsQuery(page, pageSize, search, contactId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get contactRelationship by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("contact-relationships.view")]
    public async Task<IActionResult> GetById(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var query = new GetContactRelationshipByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new contactRelationship
    /// </summary>
    [HttpPost]
    [PermissionRequired("contact-relationships.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateContactRelationshipRequest request,
        CancellationToken ct = default
    )
    {
        var command = new ContactRelationshipCreateWireCommand(
            request.SourceContactId,
            request.TargetContactId,
            request.RelationshipType,
            request.ValidFrom,
            request.ValidTo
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
    /// Update an existing contactRelationship
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("contact-relationships.update")]
    public async Task<IActionResult> Update(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] UpdateContactRelationshipRequest request,
        CancellationToken ct = default
    )
    {
        var command = new ContactRelationshipUpdateWireCommand(
            id,
            request.SourceContactId,
            request.TargetContactId,
            request.RelationshipType,
            request.ValidFrom,
            request.ValidTo,
            request.RowVersion
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete a contactRelationship (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("contact-relationships.delete")]
    public async Task<IActionResult> Delete(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var command = new DeleteContactRelationshipCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
