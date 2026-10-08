using API.Extensions;
using Asp.Versioning;
using Core.Application.Common;
using Core.Application.Authorization;
using AstraFlow.Mediator;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PartyKernel.Application.Commands;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Queries;

namespace API.Controllers;

/// <summary>
/// Party management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("PartyKernel")]
[Authorize]
[EnableRateLimiting("per-user")]
public class PartiesController : ControllerBase
{
    private readonly ISender _mediator;

    public PartiesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of parties
    /// </summary>
    [HttpGet]
    [PermissionRequired("parties.view")]
    public async Task<IActionResult> GetAll(
          [FromQuery] int page = 1,
          [FromQuery] int pageSize = 20,
          [FromQuery] string? search = null,
          CancellationToken ct = default)
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        var query = new GetPartiesQuery(page, pageSize, search);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get party by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("parties.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetPartyByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get a tenant-scoped Party with its safe typed profile projection.
    /// </summary>
    [HttpGet("{id}/profile")]
    [PermissionRequired("parties.view")]
    public async Task<IActionResult> GetProfile(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetPartyProfileByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a Person and its Party identity atomically.
    /// </summary>
    [HttpPost("people")]
    [PermissionRequired("parties.create")]
    [PermissionRequired("party-people.create")]
    public async Task<IActionResult> CreatePerson([FromBody] CreatePersonRequest request, CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new CreatePersonCommand(request.FullName, request.DateOfBirth, request.IsMinor), ct);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return CreatedAtAction(nameof(GetProfile), new { id = result.Value }, new
        {
            id = result.Value,
            type = "Person",
            displayName = request.FullName,
            fullName = request.FullName
        });
    }

    /// <summary>
    /// Create an Organization and its Party identity atomically.
    /// </summary>
    [HttpPost("organizations")]
    [PermissionRequired("parties.create")]
    [PermissionRequired("party-organizations.create")]
    public async Task<IActionResult> CreateOrganization([FromBody] CreateOrganizationRequest request, CancellationToken ct = default)
    {
        var displayName = string.IsNullOrWhiteSpace(request.DisplayName) ? request.LegalName : request.DisplayName;
        var result = await _mediator.Send(
            new CreateOrganizationCommand(request.LegalName, displayName), ct);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return CreatedAtAction(nameof(GetProfile), new { id = result.Value }, new
        {
            id = result.Value,
            type = "Organization",
            displayName,
            legalName = request.LegalName
        });
    }

    /// <summary>
    /// Create a new party
    /// </summary>
    [HttpPost]
    [PermissionRequired("parties.create")]
    public async Task<IActionResult> Create(
          [FromBody] CreatePartyRequest request,
          CancellationToken ct = default)
    {
        var command = new CreatePartyCommand(
        request.Type,
        request.DisplayName,
        request.LinkedAdminId,
        request.LinkedUserId
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return CreatedAtAction(nameof(GetById), new { id = result.Value }, new { id = result.Value });
    }

    /// <summary>
    /// Update an existing party
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("parties.update")]
    public async Task<IActionResult> Update(
          string id,
          [FromBody] UpdatePartyRequest request,
          CancellationToken ct = default)
    {
        var command = new UpdatePartyCommand(
        id,
        request.Type,
        request.DisplayName,
        request.LinkedAdminId,
        request.LinkedUserId
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Delete a party (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("parties.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeletePartyCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
