using API.Extensions;
using API.Filters;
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
    private readonly ISender _mediator;

    public ContactPointsController(ISender mediator)
    {
        _mediator = mediator;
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
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? contactId = null,
        CancellationToken ct = default
    )
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        var query = new GetContactPointsQuery(page, pageSize, search, contactId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get contactPoint by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("contact-points.view")]
    public async Task<IActionResult> GetById(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var query = new GetContactPointByIdQuery(id);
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
        var command = new ContactPointCreateWireCommand(
            request.ContactId,
            request.Type,
            request.Value,
            request.IsPrimary
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var encryptedId = result.Value;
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
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] UpdateContactPointRequest request,
        CancellationToken ct = default
    )
    {
        var command = new ContactPointUpdateWireCommand(
            id,
            request.ContactId,
            request.Type,
            request.Value,
            request.IsPrimary,
            request.RowVersion
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete a contactPoint (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("contact-points.delete")]
    public async Task<IActionResult> Delete(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var command = new DeleteContactPointCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
