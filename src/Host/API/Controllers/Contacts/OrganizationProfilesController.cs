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
/// OrganizationProfile management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/organization-profiles")]
[BelongsToModule("Contacts")]
[Tags("Contacts")]
[Authorize]
[EnableRateLimiting("per-user")]
[API.Filters.Resource("organization-profiles")]
public class OrganizationProfilesController : ControllerBase
{
    private readonly ISender _mediator;

    public OrganizationProfilesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of organizationProfiles
    /// </summary>
    [HttpGet]
    [PermissionRequired("organization-profiles.view")]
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

        var query = new GetOrganizationProfilesQuery(page, pageSize, search, contactId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get organizationProfile by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("organization-profiles.view")]
    public async Task<IActionResult> GetById(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var query = new GetOrganizationProfileByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new organizationProfile
    /// </summary>
    [HttpPost]
    [PermissionRequired("organization-profiles.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateOrganizationProfileRequest request,
        CancellationToken ct = default
    )
    {
        var command = new OrganizationProfileCreateWireCommand(
            request.ContactId,
            request.LegalName,
            request.TaxId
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
    /// Update an existing organizationProfile
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("organization-profiles.update")]
    public async Task<IActionResult> Update(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] UpdateOrganizationProfileRequest request,
        CancellationToken ct = default
    )
    {
        var command = new OrganizationProfileUpdateWireCommand(
            id,
            request.ContactId,
            request.LegalName,
            request.TaxId,
            request.RowVersion
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete a organizationProfile (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("organization-profiles.delete")]
    public async Task<IActionResult> Delete(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var command = new DeleteOrganizationProfileCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
