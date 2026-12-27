using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.RecycleBin;
using global::Identity.Application.Queries.RecycleBin;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Endpoints for viewing and restoring soft-deleted entities from the recycle bin.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/recycle-bin")]
[OperationalUserOnly]
[BelongsToModule("System")]
[EnableRateLimiting("per-user")]
public sealed class RecycleBinController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of the <see cref="RecycleBinController"/> class.
    /// </summary>
    /// <param name="mediator">The AstraFlow mediator sender.</param>
    public RecycleBinController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Gets all soft-deleted items grouped by entity type.
    /// </summary>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>The grouped list of recoverable soft-deleted records.</returns>
    [HttpGet]
    [PermissionRequired("recycle_bin.view")]
    public async Task<IActionResult> GetDeletedItems(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetDeletedItemsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Restores a single soft-deleted item by entity type and encrypted identifier.
    /// </summary>
    /// <param name="entityType">Entity type: tenant, user, customeraccount, role, or usergroup.</param>
    /// <param name="id">Encrypted entity identifier.</param>
    /// <param name="restoreUsers">Whether associated group users should also be restored.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>An empty 200 OK response when restoration succeeds.</returns>
    [HttpPost("{entityType}/{id}/restore")]
    [PermissionRequired("recycle_bin.restore")]
    public async Task<IActionResult> RestoreItem(
        string entityType,
        string id,
        [FromQuery] bool restoreUsers = false,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new RestoreDeletedItemCommand(entityType, id, restoreUsers),
            ct
        );
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Restores multiple soft-deleted items in a single bulk operation.
    /// </summary>
    /// <param name="items">The list of soft-deleted items to restore.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>An object containing the count of restored items.</returns>
    [HttpPost("bulk-restore"), EnableRateLimiting("mutation-api")]
    [PermissionRequired("recycle_bin.restore")]
    public async Task<IActionResult> BulkRestoreItems(
        [FromBody] List<BulkRestoreItemRequest> items,
        CancellationToken ct
    )
    {
        var command = new BulkRestoreDeletedItemsCommand(
            items.Select(i => new BulkRestoreItem(i.EntityType, i.Id, i.RestoreUsers)).ToList()
        );
        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentOkResult(result, restoredCount => new { restoredCount });
    }
}
