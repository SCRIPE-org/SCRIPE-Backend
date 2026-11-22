using API.Extensions;
using Core.Application.Authorization;
using global::Identity.Application.Commands.Menu;
using global::Identity.Application.DTOs.Menu;
using global::Identity.Application.Queries.Menu;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="MenusController"/> covering authorized navigation trees and workspace discovery.
/// </summary>
public sealed partial class MenusController
{
    /// <summary>
    /// Gets authorized menu items, routes, descriptors, workspace groups, and resolved landing
    /// for the current authenticated admin (single-pass bootstrap when <paramref name="workspace"/> is omitted,
    /// or JIT single-workspace fetch when <paramref name="workspace"/> is specified).
    /// </summary>
    /// <param name="workspace">Optional workspace key to load a specific workspace tree.</param>
    /// <param name="redirect">Optional deep-link redirect target evaluated at Tier 1.</param>
    /// <returns>The authorized navigation payload for bootstrap or the requested workspace.</returns>
    [HttpGet("navigation")]
    [AdminOnly]
    [ProducesResponseType(typeof(AuthorizedNavigationResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAuthorizedNavigation(
        [FromQuery] string? workspace = null,
        [FromQuery] string? redirect = null
    )
    {
        var result = await _mediator.Send(new GetAuthorizedNavigationQuery(workspace, redirect));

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
    /// Gets lightweight workspace metadata stubs for the primary rail switcher and ensures default pins are bootstrapped.
    /// </summary>
    /// <returns>A list of authorized workspace metadata stubs.</returns>
    [HttpGet("navigation/workspaces")]
    [AdminOnly]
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
    /// Toggles a workspace pin for the current authenticated admin.
    /// </summary>
    /// <param name="key">The unique workspace key.</param>
    /// <returns>The updated pin state and pin sort order wrapped in the standard API envelope.</returns>
    [HttpPost("navigation/workspaces/{key}/pin")]
    [AdminOnly]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ToggleWorkspacePin(string key)
    {
        var result = await _mediator.Send(new ToggleWorkspacePinCommand(key));

        return this.ToIdempotentOkResult(
            result,
            value => new
            {
                statusCode = 200,
                message = "Workspace pin toggled",
                data = new { isPinned = value.IsPinned, pinSortOrder = value.PinSortOrder },
                errors = (object?)null,
            }
        );
    }

    /// <summary>
    /// Gets a flat list of all accessible routes for the current admin across every workspace.
    /// </summary>
    /// <returns>The complete authorized route set and per-workspace route map.</returns>
    [HttpGet("navigation/routes")]
    [AdminOnly]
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
    /// Gets all active menu overrides for the current authenticated admin across applicable scopes.
    /// </summary>
    /// <returns>The list of active menu override records.</returns>
    [HttpGet("navigation/overrides")]
    [AdminOnly]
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
    /// Gets the lazy flat catalog of authorized landing target workspaces and leaf routes
    /// across all unlocked workspaces for the current authenticated admin.
    /// </summary>
    /// <param name="scopeMode">
    /// Optional scope filter: <c>current_context</c> (default), <c>platform_role</c>, or <c>tenant_role</c>.
    /// </param>
    /// <returns>The flat authorized landing targets catalog.</returns>
    [HttpGet("navigation/landing-targets")]
    [AdminOnly]
    [ProducesResponseType(typeof(LandingTargetsCatalogResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetLandingTargets([FromQuery] string? scopeMode = null)
    {
        var result = await _mediator.Send(new GetLandingTargetsQuery(scopeMode));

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
}
