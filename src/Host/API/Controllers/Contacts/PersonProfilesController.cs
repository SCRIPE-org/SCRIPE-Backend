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
/// PersonProfile management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/person-profiles")]
[BelongsToModule("Contacts")]
[Tags("Contacts")]
[API.Filters.Resource("person-profiles")]
[Authorize]
[EnableRateLimiting("per-user")]
public class PersonProfilesController : ControllerBase
{
    private readonly ISender _mediator;

    public PersonProfilesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of personProfiles
    /// </summary>
    [HttpGet]
    [PermissionRequired("person-profiles.view")]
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

        var query = new GetPersonProfilesQuery(page, pageSize, search, contactId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get personProfile by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("person-profiles.view")]
    public async Task<IActionResult> GetById(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var query = new GetPersonProfileByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new personProfile
    /// </summary>
    [HttpPost]
    [PermissionRequired("person-profiles.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreatePersonProfileRequest request,
        CancellationToken ct = default
    )
    {
        var command = new PersonProfileCreateWireCommand(
            request.ContactId,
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

        var encryptedId = result.Value;
        return CreatedAtAction(nameof(GetById), new { id = encryptedId }, new { id = encryptedId });
    }

    /// <summary>
    /// Update an existing personProfile
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("person-profiles.update")]
    public async Task<IActionResult> Update(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] UpdatePersonProfileRequest request,
        CancellationToken ct = default
    )
    {
        var command = new PersonProfileUpdateWireCommand(
            id,
            request.ContactId,
            request.FirstName,
            request.LastName,
            request.DateOfBirth,
            request.IsMinor,
            request.RowVersion
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete a personProfile (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("person-profiles.delete")]
    public async Task<IActionResult> Delete(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var command = new DeletePersonProfileCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
