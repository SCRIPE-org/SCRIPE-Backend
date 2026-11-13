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
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Menu management endpoints.
/// All IDs are encrypted in transit — decrypted on input, encrypted on output.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("System")]
[EnableRateLimiting("per-user")]
public class MenusController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public MenusController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Get all menu items as a tree for admin management.
    /// Includes inactive items. Requires menus.view permission.
    /// </summary>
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
    /// Get menu items for the current authenticated admin.
    /// When workspace is omitted â†’ returns only the DEFAULT workspace's menu tree
    ///   + lightweight WorkspaceStub metadata for all other workspaces (JIT pattern).
    /// When workspace is provided â†’ returns only that workspace's flat tree (JIT load on switch).
    /// </summary>
    [HttpGet("navigation")]
    [Authorize]
    [ProducesResponseType(typeof(AuthorizedNavigationResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAuthorizedNavigation([FromQuery] string? workspace = null)
    {
        var result = await _mediator.Send(new GetAuthorizedNavigationQuery(workspace));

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
    /// Get lightweight workspace metadata stubs (no menu items) for the primary rail workspace switcher.
    /// Returns only workspace IDs, keys, names, icons, and types — no menu items at all.
    /// Menu items for each workspace are loaded lazily on demand via GET /Menus/navigation?workspace={key}.
    /// Payload: O(N workspaces Ã— ~8 fields) instead of O(N Ã— M menu items Ã— K children).
    ///
    /// Also runs the pin bootstrap command (idempotent no-op after first login).
    /// The bootstrap is a write operation that lives in a Command, not the Query, to preserve CQRS.
    /// </summary>
    [HttpGet("navigation/workspaces")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<WorkspaceStub>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAuthorizedWorkspaces()
    {
        // Bootstrap: auto-pin the admin's first workspace if they have no pins yet.
        // Idempotent — no-op after first call. Safe under concurrent requests (unique index guard).
        await _mediator.Send(new BootstrapAdminPinsCommand());

        var result = await _mediator.Send(new GetAuthorizedWorkspacesQuery());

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
    /// Toggle a workspace pin for the current admin.
    /// Returns data.isPinned boolean and data.pinSortOrder to indicate the new state.
    /// </summary>
    [HttpPost("navigation/workspaces/{key}/pin")]
    [AdminOnly]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ToggleWorkspacePin(string key)
    {
        var result = await _mediator.Send(new ToggleWorkspacePinCommand(key));

        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        return Ok(
            new
            {
                statusCode = 200,
                message = "Workspace pin toggled",
                data = new
                {
                    isPinned = result.Value.IsPinned,
                    pinSortOrder = result.Value.PinSortOrder,
                },
                errors = (object?)null,
            }
        );
    }

    /// <summary>
    /// Get a flat list of ALL routes the current admin can access, across every workspace.
    ///
    /// This is called ONCE on login (Option B / Eager Routes strategy).
    /// The response feeds the frontend NavigationStore's allRoutes Set, giving the
    /// route guard a complete registry before any workspace menu tree is loaded.
    /// This eliminates the entire class of "not-authorized" race conditions during
    /// JIT workspace fetches.
    ///
    /// Payload: ~2 KB for a typical admin (route strings only, no tree structure).
    /// Also returns WorkspaceRouteMap so the frontend can pre-seed per-workspace
    /// route sets for instant workspace switching without refetching.
    /// </summary>
    [HttpGet("navigation/routes")]
    [Authorize]
    [ProducesResponseType(typeof(AuthorizedRoutesResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAuthorizedRoutes()
    {
        var result = await _mediator.Send(new GetAuthorizedRoutesQuery());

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
    /// Get all menu overrides for the current authenticated admin.
    /// Returns overrides across applicable scopes (User, Tenant).
    /// </summary>
    [HttpGet("navigation/overrides")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<MenuOverrideDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetActiveMenuOverrides()
    {
        var result = await _mediator.Send(new GetActiveMenuOverridesQuery());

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
    /// Create a new menu item (Admin only).
    /// </summary>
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

        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        return CreatedAtAction(
            nameof(GetAuthorizedNavigation),
            new { id = _idEncryption.Encrypt(result.Value) },
            new
            {
                statusCode = 201,
                message = "Menu item created",
                data = new { id = _idEncryption.Encrypt(result.Value) },
                errors = (object?)null,
            }
        );
    }

    /// <summary>
    /// Update an existing menu item (Admin only).
    /// </summary>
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

        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        return Ok(
            new
            {
                statusCode = 200,
                message = "Menu item updated",
                errors = (object?)null,
            }
        );
    }

    /// <summary>
    /// Delete a menu item (Admin only). Soft-delete.
    /// </summary>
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

        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        return Ok(
            new
            {
                statusCode = 200,
                message = "Menu item deleted",
                errors = (object?)null,
            }
        );
    }

    /// <summary>
    /// Reorder menu items (drag-drop). Bulk update order and parent.
    /// </summary>
    [HttpPut("reorder")]
    [AdminOnly]
    [PermissionRequired("menus.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Reorder([FromBody] ReorderMenuItemsRequest request)
    {
        var items = new List<ReorderItem>();
        foreach (var i in request.Items)
        {
            var decryptedItemId = _idEncryption.TryDecrypt(i.Id);
            if (decryptedItemId is null || decryptedItemId == Guid.Empty)
                return this.BadRequestError(
                    "Invalid menu item ID in reorder list.",
                    ErrorCodes.InvalidId
                );

            Guid? decryptedParentId = null;
            if (i.ParentMenuItemId != null)
            {
                decryptedParentId = _idEncryption.TryDecrypt(i.ParentMenuItemId);
                if (decryptedParentId is null || decryptedParentId == Guid.Empty)
                    return this.BadRequestError(
                        "Invalid parent menu item ID in reorder list.",
                        ErrorCodes.InvalidId
                    );
            }

            items.Add(new ReorderItem(decryptedItemId.Value, i.Order, decryptedParentId));
        }
        var result = await _mediator.Send(new ReorderMenuItemsCommand(items));

        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        return Ok(
            new
            {
                statusCode = 200,
                message = "Menu items reordered",
                errors = (object?)null,
            }
        );
    }

    /// <summary>
    /// Set role menu visibility for a specific menu item.
    /// </summary>
    [HttpPut("role-visibility")]
    [AdminOnly]
    [PermissionRequired("menus.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SetRoleMenuVisibility(
        [FromBody] SetRoleMenuVisibilityRequest request
    )
    {
        var decryptedRoleId = _idEncryption.TryDecrypt(request.RoleId);
        var decryptedMenuItemId = _idEncryption.TryDecrypt(request.MenuItemId);
        if (
            decryptedRoleId is null
            || decryptedRoleId == Guid.Empty
            || decryptedMenuItemId is null
            || decryptedMenuItemId == Guid.Empty
        )
            return this.BadRequestError("Invalid role or menu item ID.", ErrorCodes.InvalidId);

        var result = await _mediator.Send(
            new SetRoleMenuVisibilityCommand(
                decryptedRoleId.Value,
                decryptedMenuItemId.Value,
                request.IsVisible
            )
        );

        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        return Ok(
            new
            {
                statusCode = 200,
                message = "Role menu visibility updated",
                errors = (object?)null,
            }
        );
    }

    // â”€â”€ Menu Overrides â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Save (upsert) a menu override for a specific scope.
    /// </summary>
    [HttpPost("overrides")]
    [AdminOnly]
    [PermissionRequired("menus.customize")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> SaveOverride([FromBody] SaveMenuOverrideRequest request)
    {
        var decryptedMenuItemIdOrNull = _idEncryption.TryDecrypt(request.MenuItemId);
        if (decryptedMenuItemIdOrNull is null || decryptedMenuItemIdOrNull == Guid.Empty)
            return this.BadRequestError("Invalid menu item ID.", ErrorCodes.InvalidId);
        var decryptedMenuItemId = decryptedMenuItemIdOrNull.Value;

        // Handle ParentMenuItemIdOverride:
        // - null/absent = don't override parent (keep base)
        // - empty string "" = move to root (no parent) â†’ use Guid.Empty as sentinel
        // - valid ID = reparent to that item
        Guid? decryptedParentId;
        if (request.ParentMenuItemIdOverride == null)
        {
            decryptedParentId = null; // Don't override parent
        }
        else if (string.IsNullOrWhiteSpace(request.ParentMenuItemIdOverride))
        {
            decryptedParentId = Guid.Empty; // Sentinel: move to root
        }
        else
        {
            var decryptedOverrideParentId = _idEncryption.TryDecrypt(
                request.ParentMenuItemIdOverride
            );
            if (decryptedOverrideParentId is null || decryptedOverrideParentId == Guid.Empty)
                return this.BadRequestError(
                    "Invalid parent menu item override ID.",
                    ErrorCodes.InvalidId
                );
            decryptedParentId = decryptedOverrideParentId.Value;
        }

        var result = await _mediator.Send(
            new SaveMenuOverrideCommand(
                decryptedMenuItemId,
                request.Scope,
                request.NameEnOverride,
                request.NameArOverride,
                request.OrderOverride,
                decryptedParentId,
                request.IsHidden
            )
        );

        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        return Ok(
            new
            {
                statusCode = 200,
                message = "Menu override saved",
                data = new { id = _idEncryption.Encrypt(result.Value) },
            }
        );
    }

    /// <summary>
    /// Delete a menu override by ID.
    /// </summary>
    [HttpDelete("overrides/{id}")]
    [AdminOnly]
    [PermissionRequired("menus.customize")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> DeleteOverride(string id)
    {
        var decryptedId = _idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid menu override ID.", ErrorCodes.InvalidId);
        var result = await _mediator.Send(new DeleteMenuOverrideCommand(decryptedId.Value));

        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        return Ok(
            new
            {
                statusCode = 200,
                message = "Menu override deleted",
                errors = (object?)null,
            }
        );
    }
}

// â”€â”€ Request DTOs â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>
/// Represents the SaveMenuOverrideRequest type.
/// </summary>
public sealed record SaveMenuOverrideRequest(
    string MenuItemId,
    global::Identity.Domain.Entities.MenuOverrideScope Scope,
    string? NameEnOverride,
    string? NameArOverride,
    int? OrderOverride,
    string? ParentMenuItemIdOverride,
    bool IsHidden
);
