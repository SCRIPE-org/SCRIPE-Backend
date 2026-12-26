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
/// Marketplace App Categories — Manage the storefront category taxonomy.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/marketplace/categories")]
[Authorize]
[BelongsToModule("Marketplace")]
[EnableRateLimiting("per-user")]
public class AppCategoryController(ISender mediator, IIdEncryptionService idEncryption)
    : ControllerBase
{
    /// <summary>List all categories with their app counts</summary>
    [HttpGet]
    [PermissionRequired("applistings.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var result = await mediator.Send(new GetAppCategoriesQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get a single category by ID</summary>
    [HttpGet("{id}")]
    [PermissionRequired("applistings.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.NotFoundError("Invalid category ID.");
        var result = await mediator.Send(new GetAppCategoryByIdQuery(decryptedId.Value), ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return Ok(result.Value);
    }

    /// <summary>Create a new marketplace category</summary>
    [HttpPost]
    [Authorize(Policy = "PlatformAdminPolicy")]
    [PermissionRequired("marketplacesettings.manage")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(
        [FromBody] CreateAppCategoryRequest request,
        CancellationToken ct
    )
    {
        var command = new CreateAppCategoryCommand(
            request.NameEn,
            request.NameAr,
            request.Slug,
            request.Icon,
            request.Description,
            request.SortOrder
        );

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        var encryptedId = idEncryption.Encrypt(result.Value);
        return Created($"api/v1/marketplace/categories/{encryptedId}", new { id = encryptedId });
    }

    /// <summary>Update an existing category</summary>
    [HttpPut("{id}")]
    [Authorize(Policy = "PlatformAdminPolicy")]
    [PermissionRequired("marketplacesettings.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateAppCategoryRequest request,
        CancellationToken ct
    )
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid category ID.");
        var command = new UpdateAppCategoryCommand(
            decryptedId.Value,
            request.NameEn,
            request.NameAr,
            request.Slug,
            request.Icon,
            request.Description,
            request.SortOrder
        );

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>Delete a category</summary>
    [HttpDelete("{id}")]
    [Authorize(Policy = "PlatformAdminPolicy")]
    [PermissionRequired("marketplacesettings.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid category ID.");
        var result = await mediator.Send(new DeleteAppCategoryCommand(decryptedId.Value), ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }
}
