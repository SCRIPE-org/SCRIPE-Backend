using API.Extensions;
using Core.Application.Authorization;
using CRM.Application.Commands.Leads;
using CRM.Application.DTOs.Leads;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers.CRM;

/// <summary>
/// Dynamic workflow stage transitions and unassigned lead claiming endpoints for <see cref="LeadsController"/>.
/// </summary>
public partial class LeadsController
{
    /// <summary>
    /// Moves a CRM Lead across dynamic 2..N workflow stages, evaluating exit gates and 4-category workflow rules.
    /// </summary>
    [HttpPost("{id}/move-stage")]
    [PermissionRequired("crm.leads.update")]
    public async Task<IActionResult> MoveLeadStage(
        string id,
        [FromBody] MoveLeadStageRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new MoveLeadStageCommand(
            LeadId: id,
            TargetStageKey: request.TargetStageKey,
            Reason: request.Reason,
            AuditNote: request.AuditNote,
            QualificationNotes: request.QualificationNotes,
            DisqualificationReasonCode: request.DisqualificationReasonCode,
            ExpectedRowVersion: request.ExpectedRowVersion,
            CustomFields: request.CustomFields,
            CanonicalContactId: request.CanonicalContactId,
            AccountId: request.AccountId,
            EstimatedValue: request.EstimatedValue,
            Currency: request.Currency,
            ConvertDealTitle: request.ConvertDealTitle,
            TargetDealPipelineId: request.TargetDealPipelineId,
            TransitionId: request.TransitionId,
            ContactId: request.ContactId,
            OwnerUserId: request.OwnerUserId,
            NextStepSummary: request.NextStepSummary
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Atomically claims an unassigned CRM lead for the authenticated user.
    /// </summary>
    [HttpPost("{id}/claim")]
    [PermissionRequired("crm.leads.triage_unassigned")]
    public async Task<IActionResult> ClaimUnassignedLead(
        [FromRoute] string id,
        [FromQuery] string? expectedRowVersion = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new ClaimUnassignedLeadCommand(id, expectedRowVersion),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
