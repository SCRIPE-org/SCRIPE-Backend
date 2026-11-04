using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using CRM.Application.Activities.Commands;
using CRM.Application.Activities.DTOs;
using CRM.Application.Activities.Queries;
using CRM.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.CRM;

/// <summary>
/// CRM Sales Activities timeline and follow-up endpoints.
/// Governed by D5/B (append-only timeline, WorkManagement follow-ups) and D4/B parent record scoping.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/crm/activities")]
[BelongsToModule("CRM")]
[Resource("crm.activities")]
[Authorize]
[EnableRateLimiting("per-user")]
public class ActivitiesController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public ActivitiesController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Gets a paged list of activities for a parent CRM entity (lead, account, or opportunity).
    /// Enforces D4/B visibility on the parent record.
    /// </summary>
    [HttpGet]
    [PermissionRequired("crm.activities.read")]
    public async Task<IActionResult> GetActivities(
        [FromQuery] string? leadId = null,
        [FromQuery] string? accountId = null,
        [FromQuery] string? opportunityId = null,
        [FromQuery] SalesActivityKind? activityKind = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = new GetSalesActivitiesQuery(
            LeadId: leadId,
            AccountId: accountId,
            OpportunityId: opportunityId,
            ActivityKind: activityKind,
            Page: page,
            PageSize: pageSize
        );

        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Logs a new sales activity (note, call log, meeting log) linked to a CRM entity.
    /// </summary>
    [HttpPost]
    [PermissionRequired("crm.activities.create")]
    public async Task<IActionResult> CreateActivity(
        [FromBody] CreateSalesActivityRequestDto request,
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

        var command = new CreateSalesActivityCommand(
            ActivityKind: request.ActivityKind,
            Summary: request.Summary,
            BodyText: request.BodyText,
            LeadId: request.LeadId,
            AccountId: request.AccountId,
            OpportunityId: request.OpportunityId,
            ContainsPii: request.ContainsPii,
            OccurredAtUtc: request.OccurredAtUtc
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Schedules a WorkManagement follow-up task attached to an existing CRM activity.
    /// </summary>
    [HttpPost("{id}/follow-up")]
    [PermissionRequired("crm.activities.followup")]
    public async Task<IActionResult> CreateFollowUp(
        string id,
        [FromBody] CreateActivityFollowUpRequestDto request,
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

        var command = new CreateActivityFollowUpCommand(
            ActivityId: id,
            Title: request.Title,
            Description: request.Description,
            AssigneeUserId: request.AssigneeUserId,
            DueAtUtc: request.DueAtUtc
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, result.Value)
            : this.ErrorResult(result.Error);
    }
}
