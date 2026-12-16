using API.Extensions;
using Core.Application.Authorization;
using Core.Application.Common;
using global::Identity.Application.Commands.Menu;
using global::Identity.Application.DTOs.Menu;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="MenusController"/> covering menu item reordering and tenant/user overrides.
/// </summary>
public sealed partial class MenusController
{
    /// <summary>
    /// Bulk-reorders menu items and updates parent relationships (admin only).
    /// </summary>
    /// <param name="request">The reorder list containing encrypted menu item IDs, target orders, and parent IDs.</param>
    /// <returns>A success envelope when menu items are reordered.</returns>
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

        return this.ToIdempotentOkResult(
            result,
            new
            {
                statusCode = 200,
                message = "Menu items reordered",
                errors = (object?)null,
            }
        );
    }

    /// <summary>
    /// Sets role-level menu visibility for a specific menu item (admin only).
    /// </summary>
    /// <param name="request">The role, menu item, and visibility state payload.</param>
    /// <returns>A success envelope when role menu visibility is updated.</returns>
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

        return this.ToIdempotentOkResult(
            result,
            new
            {
                statusCode = 200,
                message = "Role menu visibility updated",
                errors = (object?)null,
            }
        );
    }

    // ── Menu Overrides ──────────────────────────────────────────────────

    /// <summary>
    /// Saves or updates a menu override for a specific user or tenant scope (admin only).
    /// </summary>
    /// <param name="request">The menu override configuration payload.</param>
    /// <returns>A success envelope containing the encrypted override identifier.</returns>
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
        // - empty string "" = move to root (no parent) -> use Guid.Empty as sentinel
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

        return this.ToIdempotentOkResult(result, id => new
        {
            statusCode = 200,
            message = "Menu override saved",
            data = new { id = _idEncryption.Encrypt(id) },
        });
    }

    /// <summary>
    /// Deletes a menu override by encrypted identifier (admin only).
    /// </summary>
    /// <param name="id">The encrypted menu override identifier.</param>
    /// <returns>A success envelope when the menu override is deleted.</returns>
    [HttpDelete("overrides/{id}")]
    [AdminOnly]
    [PermissionRequired("menus.customize")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> DeleteOverride([FromRoute] string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return this.BadRequestError("Invalid menu override ID.", ErrorCodes.InvalidId);

        var decryptedId = _idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid menu override ID.", ErrorCodes.InvalidId);

        var result = await _mediator.Send(new DeleteMenuOverrideCommand(decryptedId.Value));

        return this.ToIdempotentOkResult(
            result,
            new
            {
                statusCode = 200,
                message = "Menu override deleted",
                errors = (object?)null,
            }
        );
    }
}
