using API.Extensions;
using Core.Application.Authorization;
using Core.Application.Common;
using global::Identity.Application.Commands.Menu;
using global::Identity.Application.DTOs.Menu;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="MenusController"/> covering role menu visibility and
/// fail-closed retirement/deferral responses for menu reordering and runtime overrides.
/// </summary>
public sealed partial class MenusController
{
    private IActionResult CustomizationEndpointGone(string message) =>
        StatusCode(
            StatusCodes.Status410Gone,
            new
            {
                statusCode = StatusCodes.Status410Gone,
                errorCode = "Menu.CustomizationDeferred",
                message,
                errors = (object?)null,
            }
        );

    /// <summary>
    /// Bulk-reorders menu items (retired under UX-DEC-07-D / VETO-825-04).
    /// </summary>
    /// <param name="request">The reorder list request payload.</param>
    /// <returns>HTTP 410 Gone because menu tree customization is retired.</returns>
    [HttpPut("reorder")]
    [AdminOnly]
    [PermissionRequired("menus.update")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public Task<IActionResult> Reorder([FromBody] ReorderMenuItemsRequest request)
    {
        _ = request;
        return Task.FromResult(
            CustomizationEndpointGone(
                "Menu tree reordering is retired (UX-DEC-07-D). Navigation structure is governed by module menu providers."
            )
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

    // ── Menu Overrides (Deferred — fail-closed under VETO-825-04 / F-SEC-003) ──

    /// <summary>
    /// Saves or updates a menu override (deferred and disabled under UX-DEC-07-D / VETO-825-04).
    /// </summary>
    /// <param name="request">The menu override configuration payload.</param>
    /// <returns>HTTP 410 Gone because runtime menu overrides are deferred.</returns>
    [HttpPost("overrides")]
    [AdminOnly]
    [PermissionRequired("menus.customize")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public Task<IActionResult> SaveOverride([FromBody] SaveMenuOverrideRequest request)
    {
        _ = request;
        return Task.FromResult(
            CustomizationEndpointGone(
                "Runtime menu overrides are deferred and disabled (F-SEC-003 / VETO-825-04). Use workspace pins and start-page policies instead."
            )
        );
    }

    /// <summary>
    /// Deletes a menu override (deferred and disabled under UX-DEC-07-D / VETO-825-04).
    /// </summary>
    /// <param name="id">The encrypted menu override identifier.</param>
    /// <returns>HTTP 410 Gone because runtime menu overrides are deferred.</returns>
    [HttpDelete("overrides/{id}")]
    [AdminOnly]
    [PermissionRequired("menus.customize")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public Task<IActionResult> DeleteOverride([FromRoute] string id)
    {
        _ = id;
        return Task.FromResult(
            CustomizationEndpointGone(
                "Runtime menu overrides are deferred and disabled (F-SEC-003 / VETO-825-04)."
            )
        );
    }
}
