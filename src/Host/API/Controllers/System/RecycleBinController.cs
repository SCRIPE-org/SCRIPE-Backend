
using Asp.Versioning;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.RecycleBin;
using global::Identity.Application.Queries.RecycleBin;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Mvc;

using Core.Application.Common;
namespace API.Controllers;

/// <summary>
/// Recycle Bin - View and restore soft-deleted entities
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/recycle-bin")]
[AdminOnly]
[BelongsToModule("System")]
public class RecycleBinController : ControllerBase
{
    private readonly ISender _mediator;

    public RecycleBinController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get all soft-deleted items grouped by entity type
    /// </summary>
    [HttpGet]
    [PermissionRequired("recycle_bin.view")]
    public async Task<IActionResult> GetDeletedItems(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetDeletedItemsQuery(), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Restore a soft-deleted item
    /// </summary>
    /// <param name="entityType">Entity type: tenant, admin, user, role</param>
    /// <param name="id">Encrypted entity ID</param>
    /// <param name="restoreAdmins"></param>
    /// <param name="ct"></param>
    [HttpPost("{entityType}/{id}/restore")]
    [PermissionRequired("recycle_bin.restore")]
    public async Task<IActionResult> RestoreItem(
        string entityType,
        string id,
        [FromQuery] bool restoreAdmins = false,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new RestoreDeletedItemCommand(entityType, id, restoreAdmins),
            ct
        );
        return result.IsSuccess ? Ok() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Bulk restore soft-deleted items
    /// </summary>
    [HttpPost("bulk-restore")]
    [PermissionRequired("recycle_bin.restore")]
    public async Task<IActionResult> BulkRestoreItems(
        [FromBody] List<BulkRestoreItemRequest> items,
        CancellationToken ct
    )
    {
        var command = new BulkRestoreDeletedItemsCommand(
            items.Select(i => new BulkRestoreItem(i.EntityType, i.Id, i.RestoreAdmins)).ToList()
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Ok(new { restoredCount = result.Value })
            : BadRequest(new { error = result.Error.Message });
    }
}

public record BulkRestoreItemRequest(string EntityType, string Id, bool RestoreAdmins = false);
