
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Workspace;
using global::Identity.Application.DTOs.Workspace;
using global::Identity.Application.Queries.Workspace;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Workspace management endpoints.
/// Workspaces define top-level navigation contexts in the Nexus dual-rail layout.
/// Each workspace has its own menu tree, color theme, and icon in the primary rail.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("System")]
[Authorize]
[EnableRateLimiting("per-user")]
// Authorization note: Workspace is a GLOBAL entity — it has no TenantId, so a
// single row is shared by every tenant and one bad write changes navigation for
// the whole platform. Reading is therefore open to any authenticated user (the
// primary rail cannot render without it), but all four mutations require the
// menus.* permissions, exactly as the sibling MenusController does. They
// previously carried [Authorize] alone, which let any authenticated end user
// rename, re-colour, disable, reorder or soft-delete platform navigation.
public sealed class WorkspacesController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public WorkspacesController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    // ── READ ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// Get all workspaces.
    /// SuperAdmins can set includeDisabled=true to see hidden workspaces.
    /// Regular admins always see only enabled workspaces.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<WorkspaceResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] bool includeDisabled = false)
    {
        var result = await _mediator.Send(new GetAllWorkspacesQuery(includeDisabled));

        if (result.IsFailure)
            return BadRequest(new { message = result.Error.Message });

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

    // ── WRITE ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Create a new custom workspace (SuperAdmin only).
    /// The Key must be unique and lowercase — it becomes the permanent workspace identifier.
    /// </summary>
    [HttpPost]
    [PermissionRequired("menus.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreateWorkspaceRequest request)
    {
        var command = new CreateWorkspaceCommand(
            request.Key.ToLowerInvariant(),
            request.NameEn,
            request.NameAr,
            request.Icon,
            request.SortOrder,
            request.ColorHue,
            request.ColorChroma
        );

        var result = await _mediator.Send(command);

        if (result.IsFailure)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(new { message = result.Error.Message }),
                _ => BadRequest(new { message = result.Error.Message }),
            };
        }

        return Created(
            $"/api/v1/workspaces",
            new
            {
                statusCode = 201,
                message = "Workspace created",
                data = new { id = _idEncryption.Encrypt(result.Value) },
                errors = (object?)null,
            }
        );
    }

    /// <summary>
    /// Update an existing workspace.
    /// System workspaces (IsSystem=true) can be renamed, reordered, or toggled but not deleted.
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("menus.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        [FromRoute] string id,
        [FromBody] UpdateWorkspaceRequest request
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return BadRequest(new { message = "Invalid workspace ID." });

        var command = new UpdateWorkspaceCommand(
            decryptedId.Value,
            request.NameEn,
            request.NameAr,
            request.Icon,
            request.SortOrder,
            request.IsEnabled,
            request.ColorHue,
            request.ColorChroma
        );

        var result = await _mediator.Send(command);

        if (result.IsFailure)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { message = result.Error.Message }),
                _ => BadRequest(new { message = result.Error.Message }),
            };
        }

        return NoContent();
    }

    /// <summary>
    /// Delete a custom workspace (SuperAdmin only).
    /// System workspaces (IsSystem=true) cannot be deleted — disable them instead.
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("menus.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete([FromRoute] string id)
    {
        var decryptedId = _idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return BadRequest(new { message = "Invalid workspace ID." });
        var result = await _mediator.Send(new DeleteWorkspaceCommand(decryptedId.Value));

        if (result.IsFailure)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { message = result.Error.Message }),
                ErrorType.Forbidden
                    => StatusCode(
                        StatusCodes.Status403Forbidden,
                        new { message = result.Error.Message }
                    ),
                _ => BadRequest(new { message = result.Error.Message }),
            };
        }

        return NoContent();
    }

    /// <summary>
    /// Reorder workspaces — used by drag-drop in the primary rail management page.
    /// Accepts an array of { id, sortOrder } pairs.
    /// </summary>
    [HttpPut("reorder")]
    [PermissionRequired("menus.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reorder([FromBody] ReorderWorkspacesRequest request)
    {
        var items = new List<(Guid Id, int SortOrder)>();
        foreach (var i in request.Items)
        {
            var decryptedItemId = _idEncryption.TryDecrypt(i.Id);
            if (decryptedItemId is null || decryptedItemId == Guid.Empty)
                return BadRequest(new { message = "Invalid workspace ID in reorder list." });
            items.Add((decryptedItemId.Value, i.SortOrder));
        }

        var result = await _mediator.Send(new ReorderWorkspacesCommand(items));

        if (result.IsFailure)
            return BadRequest(new { message = result.Error.Message });

        return NoContent();
    }
}
