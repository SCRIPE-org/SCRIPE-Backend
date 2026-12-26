using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Marketplace.Application.Commands;
using Marketplace.Application.DTOs;
using Marketplace.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.Marketplace;

/// <summary>
/// Developer Profiles — Register, manage, and verify marketplace developers.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/marketplace/developers")]
[Authorize]
[BelongsToModule("Marketplace")]
[EnableRateLimiting("per-user")]
public class DeveloperProfileController(ISender mediator, IIdEncryptionService idEncryption)
    : ControllerBase
{
    /// <summary>List all developer profiles with pagination and search</summary>
    [HttpGet]
    [PermissionRequired("developerprofiles.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new GetDeveloperProfilesQuery(page, Math.Min(pageSize, 100), search),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get a developer profile by ID</summary>
    [HttpGet("{id}")]
    [PermissionRequired("developerprofiles.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.NotFoundError("Invalid developer profile ID.");
        var result = await mediator.Send(new GetDeveloperProfileByIdQuery(decryptedId.Value), ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return Ok(result.Value);
    }

    /// <summary>Get the developer profile for a specific tenant</summary>
    [HttpGet("by-tenant/{tenantId}")]
    [PermissionRequired("developerprofiles.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByTenant(string tenantId, CancellationToken ct)
    {
        var decryptedTenantId = idEncryption.TryDecrypt(tenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return this.NotFoundError("Invalid tenant ID.");
        var result = await mediator.Send(
            new GetDeveloperProfileByTenantQuery(decryptedTenantId.Value),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return Ok(result.Value);
    }

    /// <summary>Register a new developer profile for a tenant</summary>
    [HttpPost]
    [PermissionRequired("developerprofiles.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Register(
        [FromBody] CreateDeveloperProfileRequest request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = idEncryption.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return this.BadRequestError("Invalid tenant ID.");
        var command = new RegisterDeveloperProfileCommand(
            decryptedTenantId.Value,
            request.DeveloperName,
            request.Website,
            request.SupportEmail,
            request.Bio
        );

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        var encryptedId = idEncryption.Encrypt(result.Value);
        return Created($"api/v1/marketplace/developers/{encryptedId}", new { id = encryptedId });
    }

    /// <summary>Update an existing developer profile</summary>
    [HttpPut("{id}")]
    [PermissionRequired("developerprofiles.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateDeveloperProfileRequest request,
        CancellationToken ct
    )
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid developer profile ID.");
        var command = new UpdateDeveloperProfileCommand(
            decryptedId.Value,
            request.DeveloperName,
            request.Website,
            request.SupportEmail,
            request.Bio
        );

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>Verify a developer profile (platform admin action)</summary>
    [HttpPost("{id}/verify")]
    [Authorize(Policy = "PlatformAdminPolicy")]
    [PermissionRequired("developerprofiles.verify")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Verify(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid developer profile ID.");
        var result = await mediator.Send(new VerifyDeveloperCommand(decryptedId.Value), ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }
}
