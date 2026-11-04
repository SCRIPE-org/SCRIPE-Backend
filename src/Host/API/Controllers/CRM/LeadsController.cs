using API.Extensions;
using API.Filters;
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Infrastructure.Architecture;
using CRM.Application.Leads.Commands;
using CRM.Application.Leads.DTOs;
using CRM.Application.Leads.Queries;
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
    private readonly IIdEncryptionService _idEncryption;

    public LeadsController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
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
        CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = new GetLeadsQuery(page, pageSize, search, status);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets a single CRM lead by encrypted ID if visible within caller's D4 scope.
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("crm.leads.read")]
    public async Task<IActionResult> GetLeadById(string id, CancellationToken ct = default)
    {
        var decryptedId = _idEncryption.TryDecrypt(id);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return NotFound(new ErrorResponse(404, "CRM_RECORD_NOT_FOUND", "The specified record does not exist or is out of scope."));
        }

        var query = new GetLeadByIdQuery(decryptedId.Value);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Creates a new CRM Lead under authenticated tenant context with caller as owner.
    /// Enforces idempotency via Idempotency-Key / X-Idempotency-Key header.
    /// </summary>
    [HttpPost]
    [PermissionRequired("crm.leads.create")]
    public async Task<IActionResult> CreateLead(
        [FromBody] CreateLeadRequestDto request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            idempotencyKey = Request.Headers["X-Idempotency-Key"].FirstOrDefault();
        }

        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return StatusCode(StatusCodes.Status422UnprocessableEntity, new ErrorResponse(422, "CRM_IDEMPOTENCY_KEY_REQUIRED", "Idempotency-Key header is required."));
        }

        var trimmedKey = idempotencyKey.Trim();
        if (trimmedKey.Length < 8 || trimmedKey.Length > 128)
        {
            return BadRequest(new ErrorResponse(400, "CRM_IDEMPOTENCY_KEY_REQUIRED", "Idempotency-Key must be between 8 and 128 characters."));
        }

        Guid? assignedTeamId = null;
        if (!string.IsNullOrWhiteSpace(request.AssignedTeamId))
        {
            assignedTeamId = _idEncryption.TryDecrypt(request.AssignedTeamId);
        }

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
            AssignedTeamId: assignedTeamId,
            OwnerUserId: request.OwnerUserId,
            OwnerTeamId: request.OwnerTeamId,
            IdempotencyKey: trimmedKey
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

        return CreatedAtAction(nameof(GetLeadById), new { id = result.Value.Id }, result.Value);
    }

    /// <summary>
    /// Updates an existing CRM lead with optimistic concurrency and terminal state protection.
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("crm.leads.update")]
    public async Task<IActionResult> UpdateLead(
        string id,
        [FromBody] UpdateLeadRequestDto request,
        CancellationToken ct = default)
    {
        var decryptedId = _idEncryption.TryDecrypt(id);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return NotFound(new ErrorResponse(404, "CRM_RECORD_NOT_FOUND", "The specified record does not exist or is out of scope."));
        }

        if (string.IsNullOrWhiteSpace(request.ExpectedRowVersion))
        {
            return this.ErrorResult(Error.Validation("CRM_VALIDATION_FAILED", "ExpectedRowVersion is required for concurrency control."));
        }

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
            ExpectedRowVersion: request.ExpectedRowVersion
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Assigns a new owner user or team to a CRM lead.
    /// </summary>
    [HttpPut("{id}/owner")]
    [PermissionRequired("crm.records.assign")]
    public async Task<IActionResult> AssignLeadOwner(
        string id,
        [FromBody] AssignLeadOwnerRequestDto request,
        CancellationToken ct = default)
    {
        var decryptedId = _idEncryption.TryDecrypt(id);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return NotFound(new ErrorResponse(404, "CRM_RECORD_NOT_FOUND", "The specified record does not exist or is out of scope."));
        }

        if (string.IsNullOrWhiteSpace(request.ExpectedRowVersion))
        {
            return this.ErrorResult(Error.Validation("CRM_VALIDATION_FAILED", "ExpectedRowVersion is required for concurrency control."));
        }

        var command = new AssignLeadOwnerCommand(
            LeadId: id,
            OwnerUserId: request.OwnerUserId,
            OwnerTeamId: request.OwnerTeamId,
            AssignmentReason: request.AssignmentReason,
            ExpectedRowVersion: request.ExpectedRowVersion
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Qualifies or disqualifies a CRM Lead.
    /// </summary>
    [HttpPost("{id}/qualify")]
    [PermissionRequired("crm.leads.qualify")]
    public async Task<IActionResult> QualifyLead(
        string id,
        [FromBody] QualifyLeadRequestDto request,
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

        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return StatusCode(StatusCodes.Status422UnprocessableEntity, new ErrorResponse(422, "CRM_IDEMPOTENCY_KEY_REQUIRED", "Idempotency-Key header is required."));
        }

        var command = new QualifyLeadCommand(
            LeadId: id,
            Decision: request.Decision,
            DisqualificationReasonCode: request.DisqualificationReasonCode,
            DisqualificationReason: request.DisqualificationReason,
            QualificationNotes: request.QualificationNotes,
            ExpectedRowVersion: request.ExpectedRowVersion,
            IdempotencyKey: idempotencyKey?.Trim() ?? string.Empty
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Links a PartyKernel party to a CRM Lead.
    /// </summary>
    [HttpPost("{id}/link-party")]
    [PermissionRequired("crm.leads.qualify")]
    public async Task<IActionResult> LinkParty(
        string id,
        [FromBody] LinkPartyToLeadRequestDto request,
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

        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return StatusCode(StatusCodes.Status422UnprocessableEntity, new ErrorResponse(422, "CRM_IDEMPOTENCY_KEY_REQUIRED", "Idempotency-Key header is required."));
        }

        var command = new LinkPartyToLeadCommand(
            LeadId: id,
            OrganizationPartyId: request.OrganizationPartyId,
            PersonPartyId: request.PersonPartyId,
            AccountId: request.AccountId,
            CreateMissingParties: request.CreateMissingParties,
            ExpectedRowVersion: request.ExpectedRowVersion,
            IdempotencyKey: idempotencyKey?.Trim() ?? string.Empty
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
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

        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return StatusCode(StatusCodes.Status422UnprocessableEntity, new ErrorResponse(422, "CRM_IDEMPOTENCY_KEY_REQUIRED", "Idempotency-Key header is required."));
        }

        var command = new ConvertLeadToOpportunityCommand(
            LeadId: id,
            OpportunityTitle: request.OpportunityTitle,
            EstimatedAmount: request.EstimatedAmount,
            CurrencyCode: request.CurrencyCode,
            TargetStageKey: request.TargetStageKey,
            TargetCloseDate: request.TargetCloseDate,
            DealKind: request.DealKind,
            DirectCreateRationale: request.DirectCreateRationale,
            ExpectedRowVersion: request.ExpectedRowVersion,
            IdempotencyKey: idempotencyKey?.Trim() ?? string.Empty
        );

        var result = await _mediator.Send(command, ct);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        if (result.Value.Lead.IsReplay || result.Value.Opportunity.IsReplay)
        {
            Response.Headers["Idempotency-Replayed"] = "true";
            return Ok(result.Value);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }
}
