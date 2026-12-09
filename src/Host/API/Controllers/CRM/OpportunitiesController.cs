using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using CRM.Application.Commands.Opportunities;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Queries.Opportunities;
using CRM.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.CRM;

/// <summary>
/// CRM Opportunity pipeline management endpoints.
/// Governed by D4/B Row-Level Security, Stage Gates (PD-1), Concurrency, and FLS projection.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/crm/opportunities")]
[BelongsToModule("CRM")]
[Resource("crm.opportunities")]
[Authorize]
[EnableRateLimiting("per-user")]
public class OpportunitiesController : ControllerBase
{
    private readonly ISender _mediator;

    public OpportunitiesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Gets a paged list of CRM opportunities visible to caller under D4/B visibility rules.
    /// </summary>
    [HttpGet]
    [PermissionRequired("crm.opportunities.read")]
    public async Task<IActionResult> GetOpportunities(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? stageKey = null,
        [FromQuery] OpportunityStatus? status = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] string? scope = null,
        [FromQuery] string? ownerUserId = null,
        [FromQuery] string? ownerTeamId = null,
        [FromQuery] string? pipelineId = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = new GetOpportunitiesQuery(
            Page: page,
            PageSize: pageSize,
            Search: search,
            Status: status,
            StageKey: stageKey,
            SortBy: sortBy,
            SortDirection: sortDirection,
            Scope: scope,
            OwnerUserId: ownerUserId,
            OwnerTeamId: ownerTeamId,
            PipelineId: pipelineId
        );
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets a single CRM opportunity by ID with stage history if visible within caller's D4 scope.
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("crm.opportunities.read")]
    public async Task<IActionResult> GetOpportunityById(string id, CancellationToken ct = default)
    {
        var query = new GetOpportunityByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Creates a new CRM Opportunity (direct create D2=B or linked to party/account/lead).
    /// </summary>
    [HttpPost]
    [PermissionRequired("crm.opportunities.create")]
    public async Task<IActionResult> CreateOpportunity(
        [FromBody] CreateOpportunityRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new CreateOpportunityCommand(
            Title: request.Title,
            EstimatedAmount: request.EstimatedAmount,
            CurrencyCode: request.CurrencyCode,
            TargetStageKey: request.TargetStageKey,
            TargetCloseDate: request.TargetCloseDate,
            DealKind: request.DealKind,
            PartyId: request.PartyId,
            AccountId: request.AccountId,
            LeadId: request.LeadId,
            OwnerUserId: request.OwnerUserId,
            OwnerTeamId: request.OwnerTeamId,
            DirectCreateSource: request.DirectCreateSource,
            DirectCreateRationale: request.DirectCreateRationale
        );

        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentCreatedAtActionResult(
            result,
            dto => dto.IsReplay,
            nameof(GetOpportunityById),
            dto => new { id = dto.Id }
        );
    }

    /// <summary>
    /// Updates parameters of an existing CRM Opportunity.
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("crm.opportunities.update")]
    public async Task<IActionResult> UpdateOpportunity(
        string id,
        [FromBody] UpdateOpportunityRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateOpportunityCommand(
            OpportunityId: id,
            Title: request.Title,
            EstimatedAmount: request.EstimatedAmount,
            CurrencyCode: request.CurrencyCode,
            TargetCloseDate: request.TargetCloseDate,
            DealKind: request.DealKind,
            AccountId: request.AccountId,
            PartyId: request.PartyId,
            ExpectedRowVersion: request.ExpectedRowVersion
        );

        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentOkResult(result, dto => dto.IsReplay);
    }

    /// <summary>
    /// Reassigns ownership or team responsibility of an Opportunity.
    /// </summary>
    [HttpPut("{id}/owner")]
    [PermissionRequired("crm.records.assign")]
    public async Task<IActionResult> AssignOpportunityOwner(
        string id,
        [FromBody] AssignOpportunityOwnerRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new AssignOpportunityOwnerCommand(
            OpportunityId: id,
            OwnerUserId: request.OwnerUserId,
            OwnerTeamId: request.OwnerTeamId,
            AssignmentReason: request.AssignmentReason,
            ExpectedRowVersion: request.ExpectedRowVersion
        );

        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentOkResult(result, dto => dto.IsReplay);
    }

    /// <summary>
    /// Transitions an Opportunity to an active pipeline stage with PD-1 validation.
    /// </summary>
    [HttpPost("{id}/stage")]
    [PermissionRequired("crm.opportunities.stage")]
    public async Task<IActionResult> MoveOpportunityStage(
        string id,
        [FromBody] MoveOpportunityStageRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new MoveOpportunityStageCommand(
            OpportunityId: id,
            TargetStageKey: request.TargetStageKey,
            Reason: request.Reason,
            ExpectedRowVersion: request.ExpectedRowVersion,
            PartyId: request.PartyId,
            AccountId: request.AccountId,
            EstimatedAmount: request.EstimatedAmount,
            TargetCloseDate: request.TargetCloseDate,
            PrimaryContactRole: request.PrimaryContactRole,
            SolutionFitConfirmed: request.SolutionFitConfirmed,
            StageTransitionNote: request.StageTransitionNote,
            CustomFields: request.CustomFields,
            CloseNotes: request.CloseNotes,
            LossReasonCode: request.LossReasonCode,
            CompetitorName: request.CompetitorName,
            ActualAmount: request.ActualAmount,
            WinReasonCode: request.WinReasonCode,
            TransitionId: request.TransitionId,
            ContactId: request.ContactId,
            OwnerUserId: request.OwnerUserId,
            DiscountPercent: request.DiscountPercent,
            NextStepSummary: request.NextStepSummary
        );

        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentOkResult(result, dto => dto.IsReplay);
    }

    /// <summary>
    /// Closes an Opportunity as Won or Lost with terminal state enforcement.
    /// </summary>
    [HttpPost("{id}/close")]
    [PermissionRequired("crm.opportunities.close")]
    public async Task<IActionResult> CloseOpportunity(
        string id,
        [FromBody] CloseOpportunityRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new CloseOpportunityCommand(
            OpportunityId: id,
            Outcome: request.Outcome,
            DealKind: request.DealKind,
            HqOutcomeKind: request.HqOutcomeKind,
            TargetExistingTenantId: request.TargetExistingTenantId,
            LossReasonCode: request.LossReasonCode,
            CompetitorName: request.CompetitorName,
            CloseNotes: request.CloseNotes,
            ApprovalEvidenceRef: request.ApprovalEvidenceRef,
            ExpectedRowVersion: request.ExpectedRowVersion,
            ProvisioningTenantName: request.ProvisioningTenantName,
            ProvisioningTenantCode: request.ProvisioningTenantCode,
            ProvisioningAdminEmail: request.ProvisioningAdminEmail,
            ProvisioningEditionId: request.ProvisioningEditionId,
            ProvisioningSubscriptionType: request.ProvisioningSubscriptionType
        );

        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentOkResult(result, dto => dto.IsReplay);
    }

    /// <summary>
    /// Reopens a previously closed Opportunity (PD-3 deterministic stage restoration).
    /// </summary>
    [HttpPost("{id}/reopen")]
    [PermissionRequired("crm.opportunities.reopen")]
    public async Task<IActionResult> ReopenOpportunity(
        string id,
        [FromBody] ReopenOpportunityRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new ReopenOpportunityCommand(
            OpportunityId: id,
            Reason: request.Reason,
            ExpectedRowVersion: request.ExpectedRowVersion
        );

        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentOkResult(result, dto => dto.IsReplay);
    }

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
