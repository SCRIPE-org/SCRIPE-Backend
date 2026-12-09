using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using CRM.Application.Commands.Leads;
using CRM.Application.DTOs.Leads;
using CRM.Application.Queries.Leads;
using CRM.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.CRM;

/// <summary>
/// CRM Lead intake, search, and management endpoints.
/// Governed by D4/B Row-Level Security (Owner, Team, Manager grants) and FLS projection.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/crm/leads")]
[BelongsToModule("CRM")]
[Resource("crm.leads")]
[Authorize]
[EnableRateLimiting("per-user")]
public class LeadsController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of the <see cref="LeadsController"/> class.
    /// </summary>
    public LeadsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Gets a paged list of CRM leads visible to the caller under D4/B visibility rules.
    /// </summary>
    [HttpGet]
    [PermissionRequired("crm.leads.read")]
    public async Task<IActionResult> GetLeads(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] LeadStatus? status = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] string? scope = null,
        [FromQuery] string? ownerUserId = null,
        [FromQuery] string? ownerTeamId = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await _mediator.Send(
            new GetLeadsQuery(
                Page: page,
                PageSize: pageSize,
                Search: search,
                Status: status,
                SortBy: sortBy,
                SortDirection: sortDirection,
                Scope: scope,
                OwnerUserId: ownerUserId,
                OwnerTeamId: ownerTeamId
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets a single CRM lead by encrypted ID if visible within caller's D4 scope.
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("crm.leads.read")]
    public async Task<IActionResult> GetLeadById(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetLeadByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Creates a new CRM Lead under authenticated tenant context with caller as owner.
    /// </summary>
    [HttpPost]
    [PermissionRequired("crm.leads.create")]
    public async Task<IActionResult> CreateLead(
        [FromBody] CreateLeadRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new CreateLeadCommand(
            Title: request.Title,
            FirstName: request.FirstName,
            LastName: request.LastName,
            SubmissionCompanyName: request.SubmissionCompanyName,
            SubmissionContactName: request.SubmissionContactName,
            CompanyName: request.CompanyName,
            Email: request.Email,
            SubmissionEmail: request.SubmissionEmail,
            Phone: request.Phone,
            SubmissionPhone: request.SubmissionPhone,
            SubmissionMessage: request.SubmissionMessage,
            Source: request.Source,
            SourceCode: request.SourceCode,
            SourceReference: request.SourceReference,
            EstimatedValue: request.EstimatedValue,
            Currency: request.Currency,
            Notes: request.Notes,
            AssignedTeamId: null,
            OwnerUserId: request.OwnerUserId,
            OwnerTeamId: request.OwnerTeamId ?? request.AssignedTeamId
        );

        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentCreatedAtActionResult(
            result,
            dto => dto.IsReplay,
            nameof(GetLeadById),
            dto => new { id = dto.Id }
        );
    }

    /// <summary>
    /// Updates an existing CRM lead with optimistic concurrency, terminal state protection, and durable idempotency.
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("crm.leads.update")]
    public async Task<IActionResult> UpdateLead(
        string id,
        [FromBody] UpdateLeadRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateLeadCommand(
            LeadId: id,
            Title: request.Title,
            FirstName: request.FirstName,
            LastName: request.LastName,
            SubmissionCompanyName: request.SubmissionCompanyName,
            SubmissionContactName: request.SubmissionContactName,
            CompanyName: request.CompanyName,
            Email: request.Email,
            SubmissionEmail: request.SubmissionEmail,
            Phone: request.Phone,
            SubmissionPhone: request.SubmissionPhone,
            SubmissionMessage: request.SubmissionMessage,
            Source: request.Source,
            SourceCode: request.SourceCode,
            SourceReference: request.SourceReference,
            EstimatedValue: request.EstimatedValue,
            Currency: request.Currency,
            Notes: request.Notes,
            MarkWorking: request.MarkWorking,
            ExpectedRowVersion: request.ExpectedRowVersion,
            TargetStatus: request.TargetStatus
        );

        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentOkResult(result, dto => dto.IsReplay);
    }

    /// <summary>
    /// Assigns a new owner user or team to a CRM lead with durable idempotency.
    /// </summary>
    [HttpPut("{id}/owner")]
    [PermissionRequired("crm.records.assign")]
    public async Task<IActionResult> AssignLeadOwner(
        string id,
        [FromBody] AssignLeadOwnerRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new AssignLeadOwnerCommand(
            LeadId: id,
            OwnerUserId: request.OwnerUserId,
            OwnerTeamId: request.OwnerTeamId,
            AssignmentReason: request.AssignmentReason,
            ExpectedRowVersion: request.ExpectedRowVersion
        );
        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentOkResult(result, dto => dto.IsReplay);
    }

    /// <summary>
    /// Qualifies or disqualifies a CRM Lead.
    /// </summary>
    [HttpPost("{id}/qualify")]
    [PermissionRequired("crm.leads.qualify")]
    public async Task<IActionResult> QualifyLead(
        string id,
        [FromBody] QualifyLeadRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new QualifyLeadCommand(
            LeadId: id,
            Decision: request.Decision,
            DisqualificationReasonCode: request.DisqualificationReasonCode,
            DisqualificationReason: request.DisqualificationReason,
            QualificationNotes: request.QualificationNotes,
            ExpectedRowVersion: request.ExpectedRowVersion
        );
        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentOkResult(result, dto => dto.IsReplay);
    }

    /// <summary>
    /// Links a PartyKernel party to a CRM Lead.
    /// </summary>
    [HttpPost("{id}/link-party")]
    [PermissionRequired("crm.leads.qualify")]
    public async Task<IActionResult> LinkParty(
        string id,
        [FromBody] LinkPartyToLeadRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new LinkPartyToLeadCommand(
            LeadId: id,
            OrganizationPartyId: request.OrganizationPartyId,
            PersonPartyId: request.PersonPartyId,
            AccountId: request.AccountId,
            CreateMissingParties: request.CreateMissingParties,
            ExpectedRowVersion: request.ExpectedRowVersion
        );
        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentOkResult(result, dto => dto.IsReplay);
    }

    /// <summary>
    /// Converts a qualified CRM Lead into an Opportunity and optional Account.
    /// </summary>
    [HttpPost("{id}/convert")]
    [PermissionRequired("crm.leads.qualify")]
    [PermissionRequired("crm.opportunities.create")]
    public async Task<IActionResult> ConvertLead(
        string id,
        [FromBody] ConvertLeadRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new ConvertLeadToOpportunityCommand(
            LeadId: id,
            OpportunityTitle: request.OpportunityTitle,
            EstimatedAmount: request.EstimatedAmount,
            CurrencyCode: request.CurrencyCode,
            TargetStageKey: request.TargetStageKey,
            TargetCloseDate: request.TargetCloseDate,
            DealKind: request.DealKind,
            DirectCreateRationale: request.DirectCreateRationale,
            ExpectedRowVersion: request.ExpectedRowVersion
        );
        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentCreatedResult(result, dto =>
            dto.Lead.IsReplay || dto.Opportunity.IsReplay
        );
    }

    /// <summary>
    /// Moves a CRM Lead across dynamic 2..N workflow stages (`SCRIPE-752`), evaluating exit gates and 4-category workflow rules.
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
            PartyId: request.PartyId,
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
        var result = await _mediator.Send(new ClaimUnassignedLeadCommand(id, expectedRowVersion), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
