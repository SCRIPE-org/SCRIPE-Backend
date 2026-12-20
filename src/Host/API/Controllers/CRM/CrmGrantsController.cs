using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using CRM.Application.Commands.Grants;
using CRM.Application.DTOs.Grants;
using CRM.Application.Queries.Grants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.CRM;

/// <summary>
/// CRM Manager Access Grants (delegated team, owner, and explicit record sharing) endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/crm/grants")]
[BelongsToModule("CRM")]
[Resource("crm.grants")]
[Authorize]
[EnableRateLimiting("per-user")]
public class CrmGrantsController : ControllerBase
{
    private readonly ISender _mediator;

    public CrmGrantsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Lists CRM manager access grants for the ambient tenant.
    /// </summary>
    [HttpGet]
    [PermissionRequired("crm.grants.manage")]
    [ProducesResponseType(typeof(IReadOnlyList<CrmManagerGrantDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetGrants(
        [FromQuery] bool includeInactive = false,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetCrmManagerGrantsQuery(includeInactive), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Creates a new CRM manager access grant (Team, OwnerUser, or Record share).
    /// </summary>
    [HttpPost]
    [PermissionRequired("crm.grants.manage")]
    [ProducesResponseType(typeof(CrmManagerGrantDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateGrant(
        [FromBody] CreateCrmManagerGrantRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new CreateCrmManagerGrantCommand(
            ManagerUserId: request.ManagerUserId,
            ScopeKind: request.ScopeKind,
            TargetTeamId: request.TargetTeamId,
            TargetOwnerUserId: request.TargetOwnerUserId,
            TargetEntityType: request.TargetEntityType,
            TargetEntityId: request.TargetEntityId,
            ExpiresAtUtc: request.ExpiresAtUtc
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Revokes an active CRM manager access grant.
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("crm.grants.manage")]
    public async Task<IActionResult> RevokeGrant(
        [FromRoute] string id,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new RevokeCrmManagerGrantCommand(id), ct);
        return result.IsSuccess
            ? Ok(new { revoked = result.Value })
            : this.ErrorResult(result.Error);
    }
}
