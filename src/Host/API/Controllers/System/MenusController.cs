using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Menu;
using global::Identity.Application.DTOs.Menu;
using global::Identity.Application.Queries.Menu;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Menu management endpoints. All IDs are encrypted in transit — decrypted on input, encrypted on output.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("System")]
[EnableRateLimiting("per-user")]
public sealed partial class MenusController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>
    /// Initializes a new instance of the <see cref="MenusController"/> class.
    /// </summary>
    /// <param name="mediator">The AstraFlow mediator sender.</param>
    /// <param name="idEncryption">The identifier encryption service.</param>
    public MenusController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Gets all menu items as a tree for admin management, including inactive items.
    /// </summary>
    /// <returns>The hierarchical list of all menu items.</returns>
    [HttpGet]
    [AdminOnly]
    [PermissionRequired("menus.view")]
    [ProducesResponseType(typeof(IReadOnlyList<MenuItemResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll()
    {
        var result = await _mediator.Send(new GetAllMenuItemsQuery());

        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        return Ok(
            new
            {
                statusCode = 200,
                message = "Success",
                data = result.Value,
                errors = (object?)null,
            }
        );
    }

    /// <summary>
    /// Creates a new menu item (admin only).
    /// </summary>
    /// <param name="request">The menu item creation payload.</param>
    /// <returns>The created menu item identifier wrapped in the standard API envelope.</returns>
    [HttpPost]
    [AdminOnly]
    [PermissionRequired("menus.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreateMenuItemRequest request)
    {
        Guid? parentId = null;
        if (request.ParentMenuItemId != null)
        {
            parentId = _idEncryption.TryDecrypt(request.ParentMenuItemId);
            if (parentId is null || parentId == Guid.Empty)
                return this.BadRequestError("Invalid parent menu item ID.", ErrorCodes.InvalidId);
        }

        Guid? workspaceId = null;
        if (request.WorkspaceId != null)
        {
            workspaceId = _idEncryption.TryDecrypt(request.WorkspaceId);
            if (workspaceId is null || workspaceId == Guid.Empty)
                return this.BadRequestError("Invalid workspace ID.", ErrorCodes.InvalidId);
        }

        var command = new CreateMenuItemCommand(
            request.Slug,
            request.NameEn,
            request.NameAr,
            request.Href,
            request.Icon,
            request.Order,
            parentId,
            request.Resource,
            request.TenantScopeJson,
            request.FeatureFlag,
            workspaceId,
            request.RequiresTenantContext
        );

        var result = await _mediator.Send(command);

        return this.ToIdempotentCreatedAtActionResult(
            result,
            nameof(GetAuthorizedNavigation),
            id => new { id = _idEncryption.Encrypt(id) },
            id => new
            {
                statusCode = 201,
                message = "Menu item created",
                data = new { id = _idEncryption.Encrypt(id) },
                errors = (object?)null,
            }
        );
    }

    /// <summary>
    /// Updates an existing menu item by encrypted identifier (admin only).
    /// </summary>
    /// <param name="id">The encrypted menu item identifier.</param>
    /// <param name="request">The menu item update payload.</param>
    /// <returns>A success envelope when the menu item is updated.</returns>
    [HttpPut("{id}")]
    [AdminOnly]
    [PermissionRequired("menus.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(string id, [FromBody] UpdateMenuItemRequest request)
    {
        var decryptedIdOrNull = _idEncryption.TryDecrypt(id);
        if (decryptedIdOrNull is null || decryptedIdOrNull == Guid.Empty)
            return this.BadRequestError("Invalid menu item ID.", ErrorCodes.InvalidId);
        var decryptedId = decryptedIdOrNull.Value;

        Guid? parentId = null;
        if (request.ParentMenuItemId != null)
        {
            parentId = _idEncryption.TryDecrypt(request.ParentMenuItemId);
            if (parentId is null || parentId == Guid.Empty)
                return this.BadRequestError("Invalid parent menu item ID.", ErrorCodes.InvalidId);
        }

        Guid? workspaceId = null;
        if (request.WorkspaceId != null)
        {
            workspaceId = _idEncryption.TryDecrypt(request.WorkspaceId);
            if (workspaceId is null || workspaceId == Guid.Empty)
                return this.BadRequestError("Invalid workspace ID.", ErrorCodes.InvalidId);
        }

        var command = new UpdateMenuItemCommand(
            decryptedId,
            request.Slug,
            request.NameEn,
            request.NameAr,
            request.Href,
            request.Icon,
            request.Order,
            parentId,
            request.Resource,
            request.TenantScopeJson,
            request.FeatureFlag,
            request.IsActive,
            workspaceId,
            request.RequiresTenantContext
        );

        var result = await _mediator.Send(command);

        return this.ToIdempotentOkResult(
            result,
            new
            {
                statusCode = 200,
                message = "Menu item updated",
                errors = (object?)null,
            }
        );
    }

    /// <summary>
    /// Soft-deletes a menu item by encrypted identifier (admin only).
    /// </summary>
    /// <param name="id">The encrypted menu item identifier.</param>
    /// <returns>A success envelope when the menu item is deleted.</returns>
    [HttpDelete("{id}")]
    [AdminOnly]
    [PermissionRequired("menus.delete")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id)
    {
        var decryptedId = _idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid menu item ID.", ErrorCodes.InvalidId);
        var result = await _mediator.Send(new DeleteMenuItemCommand(decryptedId.Value));

        return this.ToIdempotentOkResult(
            result,
            new
            {
                statusCode = 200,
                message = "Menu item deleted",
                errors = (object?)null,
            }
        );
    }
}
