using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Workspace;
using global::Identity.Application.DTOs.Workspace;
using global::Identity.Application.Queries.Workspace;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Workspace management endpoints defining top-level navigation contexts in the Nexus dual-rail layout.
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

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkspacesController"/> class.
    /// </summary>
    /// <param name="mediator">The AstraFlow mediator sender.</param>
    /// <param name="idEncryption">The identifier encryption service.</param>
    public WorkspacesController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    // ── READ ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// Gets all workspaces visible to the caller, optionally including disabled workspaces for SuperAdmins.
    /// </summary>
    /// <param name="includeDisabled">Whether to include disabled workspaces (SuperAdmin only).</param>
    /// <returns>The list of workspaces wrapped in the standard API envelope.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<WorkspaceResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] bool includeDisabled = false)
    {
        var result = await _mediator.Send(new GetAllWorkspacesQuery(includeDisabled));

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

    // ── WRITE ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Creates a new custom workspace (SuperAdmin only).
    /// </summary>
    /// <param name="request">The workspace creation payload with a unique lowercase key.</param>
    /// <returns>The encrypted identifier of the created workspace wrapped in the standard API envelope.</returns>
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
            return this.ErrorResult(result.Error);
        }

        return this.ToIdempotentCreatedResult(
            result,
            "/api/v1/workspaces",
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
    /// Updates an existing workspace by encrypted identifier.
    /// </summary>
    /// <param name="id">The encrypted workspace identifier.</param>
    /// <param name="request">The workspace update payload.</param>
    /// <returns>No content when the workspace is updated.</returns>
    [HttpPut("{id}")]
    [PermissionRequired("menus.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        [FromRoute] string id,
        [FromBody] UpdateWorkspaceRequest request
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid workspace ID.");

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
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Soft-deletes a custom workspace by encrypted identifier (system workspaces cannot be deleted).
    /// </summary>
    /// <param name="id">The encrypted workspace identifier.</param>
    /// <returns>No content when the workspace is deleted.</returns>
    [HttpDelete("{id}")]
    [PermissionRequired("menus.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete([FromRoute] string id)
    {
        var decryptedId = _idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid workspace ID.");
        var result = await _mediator.Send(new DeleteWorkspaceCommand(decryptedId.Value));

        if (result.IsFailure)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Bulk-reorders workspaces for primary rail navigation.
    /// </summary>
    /// <param name="request">The list of encrypted workspace IDs and target sort orders.</param>
    /// <returns>No content when reordering succeeds.</returns>
    [HttpPut("reorder")]
    [PermissionRequired("menus.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Reorder([FromBody] ReorderWorkspacesRequest request)
    {
        var items = new List<(Guid Id, int SortOrder)>();
        foreach (var i in request.Items)
        {
            var decryptedItemId = _idEncryption.TryDecrypt(i.Id);
            if (decryptedItemId is null || decryptedItemId == Guid.Empty)
                return this.BadRequestError("Invalid workspace ID in reorder list.");
            items.Add((decryptedItemId.Value, i.SortOrder));
        }

        var result = await _mediator.Send(new ReorderWorkspacesCommand(items));

        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        return NoContent();
    }
}
