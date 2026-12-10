using API.Extensions;
using Core.Application.Authorization;
using CRM.Application.Commands.Opportunities;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Queries.Opportunities;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers.CRM;

/// <summary>
/// Commercial stage-transition approval endpoints for <see cref="OpportunitiesController"/>.
/// </summary>
public partial class OpportunitiesController
{
    /// <summary>
    /// Lists recorded commercial approval decisions for an opportunity.
    /// </summary>
    [HttpGet("{id}/approvals")]
    [PermissionRequired("crm.opportunities.read")]
    [ProducesResponseType(typeof(IReadOnlyList<CrmApprovalDecisionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOpportunityApprovals(
        [FromRoute] string id,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetOpportunityApprovalsQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Records an explicit approval or rejection decision for an opportunity stage transition.
    /// </summary>
    [HttpPost("{id}/approvals")]
    [PermissionRequired("crm.approvals.decide")]
    [ProducesResponseType(typeof(CrmApprovalDecisionDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> RecordOpportunityApproval(
        [FromRoute] string id,
        [FromBody] RecordOpportunityApprovalRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new RecordOpportunityApprovalCommand(
            OpportunityId: id,
            ToStageKey: request.ToStageKey,
            RoleKey: request.RoleKey,
            Status: request.Status,
            TransitionId: request.TransitionId,
            DecisionNotes: request.DecisionNotes
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
