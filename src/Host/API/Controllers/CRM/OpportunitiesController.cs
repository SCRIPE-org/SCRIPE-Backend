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
    private readonly IIdEncryptionService _idEncryption;

    public OpportunitiesController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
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
        var decryptedId = _idEncryption.TryDecrypt(id);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return NotFound(new ErrorResponse(404, "CRM_RECORD_NOT_FOUND", "The specified record does not exist or is out of scope."));
        }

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
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            idempotencyKey = Request.Headers["X-Idempotency-Key"].FirstOrDefault();
        }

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
            DirectCreateRationale: request.DirectCreateRationale,
            IdempotencyKey: idempotencyKey?.Trim() ?? string.Empty
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        if (result.Value.IsReplay)
        {
            Response.Headers["Idempotency-Replayed"] = "true";
            return Ok(result.Value);
        }

        return CreatedAtAction(nameof(GetOpportunityById), new { id = result.Value.Id }, result.Value);
    }

    /// <summary>
    /// Updates parameters of an existing CRM Opportunity.
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("crm.opportunities.update")]
    public async Task<IActionResult> UpdateOpportunity(
        string id,
        [FromBody] UpdateOpportunityRequestDto request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null,
        CancellationToken ct = default)
    {
        var decryptedId = _idEncryption.TryDecrypt(id);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return NotFound(new ErrorResponse(404, "CRM_RECORD_NOT_FOUND", "The specified record does not exist or is out of scope."));
        }

        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            idempotencyKey = Request.Headers["X-Idempotency-Key"].FirstOrDefault();
        }

        var command = new UpdateOpportunityCommand(
            OpportunityId: id,
            Title: request.Title,
            EstimatedAmount: request.EstimatedAmount,
            CurrencyCode: request.CurrencyCode,
            TargetCloseDate: request.TargetCloseDate,
            DealKind: request.DealKind,
            AccountId: request.AccountId,
            PartyId: request.PartyId,
            ExpectedRowVersion: request.ExpectedRowVersion,
            IdempotencyKey: idempotencyKey?.Trim() ?? string.Empty
        );

        var result = await _mediator.Send(command, ct);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        if (result.Value.IsReplay)
        {
            Response.Headers["Idempotency-Replayed"] = "true";
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Reassigns ownership or team responsibility of an Opportunity.
    /// </summary>
    [HttpPut("{id}/owner")]
    [PermissionRequired("crm.records.assign")]
    public async Task<IActionResult> AssignOpportunityOwner(
        string id,
        [FromBody] AssignOpportunityOwnerRequestDto request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null,
        CancellationToken ct = default)
    {
        var decryptedId = _idEncryption.TryDecrypt(id);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return NotFound(new ErrorResponse(404, "CRM_RECORD_NOT_FOUND", "The specified record does not exist or is out of scope."));
        }

        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            idempotencyKey = Request.Headers["X-Idempotency-Key"].FirstOrDefault();
        }

        var command = new AssignOpportunityOwnerCommand(
            OpportunityId: id,
            OwnerUserId: request.OwnerUserId,
            OwnerTeamId: request.OwnerTeamId,
            AssignmentReason: request.AssignmentReason,
            ExpectedRowVersion: request.ExpectedRowVersion,
            IdempotencyKey: idempotencyKey?.Trim() ?? string.Empty
        );

        var result = await _mediator.Send(command, ct);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        if (result.Value.IsReplay)
        {
            Response.Headers["Idempotency-Replayed"] = "true";
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Transitions an Opportunity to an active pipeline stage with PD-1 validation.
    /// </summary>
    [HttpPost("{id}/stage")]
    [PermissionRequired("crm.opportunities.stage")]
    public async Task<IActionResult> MoveOpportunityStage(
        string id,
        [FromBody] MoveOpportunityStageRequestDto request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null,
        CancellationToken ct = default)
    {
        var decryptedId = _idEncryption.TryDecrypt(id);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return NotFound(new ErrorResponse(404, "CRM_RECORD_NOT_FOUND", "The specified record does not exist or is out of scope."));
        }

        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            idempotencyKey = Request.Headers["X-Idempotency-Key"].FirstOrDefault();
        }

        var command = new MoveOpportunityStageCommand(
            OpportunityId: id,
            TargetStageKey: request.TargetStageKey,
            Reason: request.Reason,
            ExpectedRowVersion: request.ExpectedRowVersion,
            IdempotencyKey: idempotencyKey?.Trim() ?? string.Empty
        );

        var result = await _mediator.Send(command, ct);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        if (result.Value.IsReplay)
        {
            Response.Headers["Idempotency-Replayed"] = "true";
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Closes an Opportunity as Won or Lost with terminal state enforcement.
    /// </summary>
    [HttpPost("{id}/close")]
    [PermissionRequired("crm.opportunities.close")]
    public async Task<IActionResult> CloseOpportunity(
        string id,
        [FromBody] CloseOpportunityRequestDto request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null,
        CancellationToken ct = default)
    {
        var decryptedId = _idEncryption.TryDecrypt(id);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return NotFound(new ErrorResponse(404, "CRM_RECORD_NOT_FOUND", "The specified record does not exist or is out of scope."));
        }

        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            idempotencyKey = Request.Headers["X-Idempotency-Key"].FirstOrDefault();
        }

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
            IdempotencyKey: idempotencyKey?.Trim() ?? string.Empty,
            ProvisioningTenantName: request.ProvisioningTenantName,
            ProvisioningTenantCode: request.ProvisioningTenantCode,
            ProvisioningAdminEmail: request.ProvisioningAdminEmail,
            ProvisioningEditionId: request.ProvisioningEditionId,
            ProvisioningSubscriptionType: request.ProvisioningSubscriptionType
        );

        var result = await _mediator.Send(command, ct);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        if (result.Value.IsReplay)
        {
            Response.Headers["Idempotency-Replayed"] = "true";
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Reopens a previously closed Opportunity (PD-3 deterministic stage restoration).
    /// </summary>
    [HttpPost("{id}/reopen")]
    [PermissionRequired("crm.opportunities.reopen")]
    public async Task<IActionResult> ReopenOpportunity(
        string id,
        [FromBody] ReopenOpportunityRequestDto request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null,
        CancellationToken ct = default)
    {
        var decryptedId = _idEncryption.TryDecrypt(id);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return NotFound(new ErrorResponse(404, "CRM_RECORD_NOT_FOUND", "The specified record does not exist or is out of scope."));
        }

        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            idempotencyKey = Request.Headers["X-Idempotency-Key"].FirstOrDefault();
        }

        var command = new ReopenOpportunityCommand(
            OpportunityId: id,
            Reason: request.Reason,
            ExpectedRowVersion: request.ExpectedRowVersion,
            IdempotencyKey: idempotencyKey?.Trim() ?? string.Empty
        );

        var result = await _mediator.Send(command, ct);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        if (result.Value.IsReplay)
        {
            Response.Headers["Idempotency-Replayed"] = "true";
        }

        return Ok(result.Value);
    }
}
