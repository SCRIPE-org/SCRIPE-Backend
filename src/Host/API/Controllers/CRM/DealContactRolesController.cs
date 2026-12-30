using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using CRM.Application.Commands.Opportunities;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Queries.Opportunities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.CRM;

/// <summary>
/// CRM Buying Committee stakeholder contact role endpoints for Opportunities (`SCRIPE-765`).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/crm/opportunities")]
[BelongsToModule("CRM")]
[Resource("crm.opportunities")]
[Authorize]
[EnableRateLimiting("per-user")]
public class DealContactRolesController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of the <see cref="DealContactRolesController"/> class.
    /// </summary>
    public DealContactRolesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Gets Buying Committee stakeholder contact roles for an Opportunity (`SCRIPE-765`).
    /// </summary>
    [HttpGet("{id}/contact-roles")]
    [PermissionRequired("crm.opportunities.read")]
    public async Task<IActionResult> GetContactRoles(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetDealContactRolesQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Adds a Buying Committee stakeholder contact role to an Opportunity (`SCRIPE-765`).
    /// </summary>
    [HttpPost("{id}/contact-roles")]
    [PermissionRequired("crm.opportunities.update")]
    public async Task<IActionResult> AddContactRole(
        string id,
        [FromBody] AddDealContactRoleRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new AddDealContactRoleCommand(
            OpportunityId: id,
            CanonicalContactId: request.CanonicalContactId,
            StakeholderRole: request.StakeholderRole,
            IsPrimary: request.IsPrimary,
            Notes: request.Notes
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Removes a Buying Committee stakeholder contact role from an Opportunity (`SCRIPE-765`).
    /// </summary>
    [HttpDelete("{id}/contact-roles/{roleId}")]
    [PermissionRequired("crm.opportunities.update")]
    public async Task<IActionResult> RemoveContactRole(
        string id,
        string roleId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new RemoveDealContactRoleCommand(id, roleId), ct);
        return result.IsSuccess
            ? Ok(new { deleted = result.Value })
            : this.ErrorResult(result.Error);
    }
}
