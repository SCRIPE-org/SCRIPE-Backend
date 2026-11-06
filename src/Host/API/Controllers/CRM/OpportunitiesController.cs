using API.Extensions;
using API.Filters;
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Infrastructure.Architecture;
using CRM.Application.Opportunities.Commands;
using CRM.Application.Opportunities.DTOs;
using CRM.Application.Opportunities.Queries;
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
        CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = new GetOpportunitiesQuery(Page: page, PageSize: pageSize, Search: search, Status: status, StageKey: stageKey);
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
        CancellationToken ct = default)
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
            dto => new { id = dto.Id });
    }

    /// <summary>
    /// Updates parameters of an existing CRM Opportunity.
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("crm.opportunities.update")]
    public async Task<IActionResult> UpdateOpportunity(
        string id,
        [FromBody] UpdateOpportunityRequestDto request,
        CancellationToken ct = default)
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
        CancellationToken ct = default)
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
        CancellationToken ct = default)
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
            StageTransitionNote: request.StageTransitionNote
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
        CancellationToken ct = default)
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
        CancellationToken ct = default)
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
    /// Gets Buying Committee stakeholder contact roles for an Opportunity (`SCRIPE-765`).
    /// </summary>
    [HttpGet("{id}/contact-roles")]
    [PermissionRequired("crm.opportunities.read")]
    public async Task<IActionResult> GetContactRoles(
        string id,
        CancellationToken ct = default)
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
        CancellationToken ct = default)
    {
        var command = new AddDealContactRoleCommand(
            OpportunityId: id,
            ContactPartyId: request.ContactPartyId,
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
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new RemoveDealContactRoleCommand(id, roleId), ct);
        return result.IsSuccess ? Ok(new { deleted = result.Value }) : this.ErrorResult(result.Error);
    }
}

