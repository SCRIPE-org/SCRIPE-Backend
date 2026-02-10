using Core.Application.Authorization;
using Identity.Application.Commands.RecycleBin;
using Identity.Application.Queries.RecycleBin;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Recycle Bin - View and restore soft-deleted entities
/// </summary>
[ApiController]
[Route("api/recycle-bin")]
[AdminOnly]
public class RecycleBinController : ControllerBase
{
    private readonly IMediator _mediator;

    public RecycleBinController(IMediator mediator)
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
    [HttpPost("{entityType}/{id}/restore")]
    [PermissionRequired("recycle_bin.restore")]
    public async Task<IActionResult> RestoreItem(string entityType, string id, CancellationToken ct)
    {
        var result = await _mediator.Send(new RestoreDeletedItemCommand(entityType, id), ct);
        return result.IsSuccess ? Ok() : BadRequest(new { error = result.Error.Message });
    }
}
