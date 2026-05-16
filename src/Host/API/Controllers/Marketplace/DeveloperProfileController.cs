using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Marketplace.Application.Commands;
using Marketplace.Application.DTOs;
using Marketplace.Application.Queries;

namespace API.Controllers.Marketplace;

/// <summary>
/// Developer Profiles — Register, manage, and verify marketplace developers.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/marketplace/developers")]
[Authorize]
[BelongsToModule("Marketplace")]
public class DeveloperProfileController(ISender mediator) : ControllerBase
{
    /// <summary>List all developer profiles with pagination and search</summary>
    [HttpGet]
    [AdminOnly]
    [PermissionRequired("developerprofiles.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(
            new GetDeveloperProfilesQuery(page, Math.Min(pageSize, 100), search), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get a developer profile by ID</summary>
    [HttpGet("{id:guid}")]
    [AdminOnly]
    [PermissionRequired("developerprofiles.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new GetDeveloperProfileByIdQuery(id), ct);
        if (!result.IsSuccess) return NotFound(new { error = result.Error.Message });
        return Ok(result.Value);
    }

    /// <summary>Get the developer profile for a specific tenant</summary>
    [HttpGet("by-tenant/{tenantId:guid}")]
    [AdminOnly]
    [PermissionRequired("developerprofiles.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByTenant(Guid tenantId, CancellationToken ct)
    {
        var result = await mediator.Send(new GetDeveloperProfileByTenantQuery(tenantId), ct);
        if (!result.IsSuccess) return NotFound(new { error = result.Error.Message });
        return Ok(result.Value);
    }

    /// <summary>Register a new developer profile for a tenant</summary>
    [HttpPost]
    [AdminOnly]
    [PermissionRequired("developerprofiles.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register([FromBody] CreateDeveloperProfileRequest request, CancellationToken ct)
    {
        var command = new RegisterDeveloperProfileCommand(
            request.TenantId, request.DeveloperName,
            request.Website, request.SupportEmail, request.Bio);

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return Created($"api/v1/marketplace/developers/{result.Value}", new { id = result.Value });
    }

    /// <summary>Update an existing developer profile</summary>
    [HttpPut("{id:guid}")]
    [AdminOnly]
    [PermissionRequired("developerprofiles.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateDeveloperProfileRequest request, CancellationToken ct)
    {
        var command = new UpdateDeveloperProfileCommand(
            id, request.DeveloperName, request.Website,
            request.SupportEmail, request.Bio);

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Verify a developer profile (platform admin action)</summary>
    [HttpPost("{id:guid}/verify")]
    [AdminOnly]
    [PermissionRequired("developerprofiles.verify")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Verify(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new VerifyDeveloperCommand(id), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }
}
