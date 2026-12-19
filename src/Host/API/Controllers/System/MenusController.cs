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
    /// Creates a new menu item (retired under UX-DEC-07-D / VETO-825-04).
    /// </summary>
    /// <param name="request">The menu item creation payload.</param>
    /// <returns>HTTP 410 Gone because menu tree customization is retired.</returns>
    [HttpPost]
    [AdminOnly]
    [PermissionRequired("menus.create")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public Task<IActionResult> Create([FromBody] CreateMenuItemRequest request)
    {
        _ = request;
        return Task.FromResult(
            CustomizationEndpointGone(
                "Menu item creation is retired (UX-DEC-07-D). Navigation items are governed by module menu providers."
            )
        );
    }

    /// <summary>
    /// Updates an existing menu item (retired under UX-DEC-07-D / VETO-825-04).
    /// </summary>
    /// <param name="id">The encrypted menu item identifier.</param>
    /// <param name="request">The menu item update payload.</param>
    /// <returns>HTTP 410 Gone because menu tree customization is retired.</returns>
    [HttpPut("{id}")]
    [AdminOnly]
    [PermissionRequired("menus.update")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public Task<IActionResult> Update(string id, [FromBody] UpdateMenuItemRequest request)
    {
        _ = id;
        _ = request;
        return Task.FromResult(
            CustomizationEndpointGone(
                "Menu item editing is retired (UX-DEC-07-D). Navigation items are governed by module menu providers."
            )
        );
    }

    /// <summary>
    /// Soft-deletes a menu item (retired under UX-DEC-07-D / VETO-825-04).
    /// </summary>
    /// <param name="id">The encrypted menu item identifier.</param>
    /// <returns>HTTP 410 Gone because menu tree customization is retired.</returns>
    [HttpDelete("{id}")]
    [AdminOnly]
    [PermissionRequired("menus.delete")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public Task<IActionResult> Delete(string id)
    {
        _ = id;
        return Task.FromResult(
            CustomizationEndpointGone(
                "Menu item deletion is retired (UX-DEC-07-D). Navigation items are governed by module menu providers."
            )
        );
    }
}
