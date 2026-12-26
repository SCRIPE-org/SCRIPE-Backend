using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OrganizationCore.Application.Commands;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Application.Queries;

namespace API.Controllers;

/// <summary>
/// Team management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("OrganizationCore")]
[API.Filters.Resource("teams")]
[Authorize]
[EnableRateLimiting("per-user")]
public class TeamsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public TeamsController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Get paginated list of teams
    /// </summary>
    [HttpGet]
    [PermissionRequired("teams.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        PaginationBounds.Normalize(ref page, ref pageSize);

        var query = new GetTeamsQuery(page, pageSize, search, sortBy, sortDirection);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get team by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("teams.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetTeamByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new team
    /// </summary>
    [HttpPost]
    [PermissionRequired("teams.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateTeamRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateTeamCommand(request.Name, request.DepartmentId);
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value },
            new { id = result.Value }
        );
    }

    /// <summary>
    /// Update an existing team
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("teams.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateTeamRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateTeamCommand(id, request.Name, request.DepartmentId);
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Delete a team (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("teams.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteTeamCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// List active members of a team.
    /// </summary>
    [HttpGet("{id}/members")]
    [PermissionRequired("teams.view")]
    public async Task<IActionResult> GetMembers(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetTeamMembersQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Add or update a team member (including team lead flag and optional temporal bounds).
    /// </summary>
    [HttpPost("{id}/members")]
    [PermissionRequired("teams.update")]
    public async Task<IActionResult> UpsertMember(
        string id,
        [FromBody] UpsertTeamMemberRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new UpsertTeamMemberCommand(
                id,
                request.UserId,
                request.StaffMemberId,
                request.IsLead,
                request.ValidFromUtc,
                request.ValidToUtc
            ),
            ct
        );
        return result.IsSuccess ? Ok(new { id = result.Value }) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Revoke a user's membership from a team.
    /// </summary>
    [HttpDelete("{id}/members/{userId}")]
    [PermissionRequired("teams.update")]
    public async Task<IActionResult> RevokeMember(
        string id,
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid userId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new RevokeTeamMemberCommand(id, _idEncryption.Encrypt(userId)),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
