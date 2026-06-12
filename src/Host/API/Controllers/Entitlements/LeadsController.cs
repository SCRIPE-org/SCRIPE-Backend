using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Leads.UpdateLeadStatus;
using Entitlements.Application.Queries.Leads;
using Entitlements.Domain.Entities;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Admin API for managing platform sales leads (Phase 5).
///
/// Endpoints:
///   GET    /api/v1/leads              → Paginated list with filter/search
///   GET    /api/v1/leads/{id}         → Full lead detail
///   PUT    /api/v1/leads/{id}/status  → Transition CRM status
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/leads")]
[Authorize]
[EnableRateLimiting("per-user")]
[BelongsToModule("Entitlements")]
public class LeadsController : ControllerBase
{
    private readonly ISender _mediator;

    public LeadsController(ISender mediator)
    {
        _mediator = mediator;
    }

    // ── List ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// Get a paginated, filterable list of platform sales leads.
    /// </summary>
    [HttpGet]
    [AdminOnly]
    [PermissionRequired("leads.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);

        LeadStatus? statusFilter = null;
        if (!string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<LeadStatus>(status, ignoreCase: true, out var parsedStatus))
        {
            statusFilter = parsedStatus;
        }

        var result = await _mediator.Send(
            new GetLeadsQuery(page, pageSize, statusFilter, search), ct);

        if (!result.IsSuccess)
            return BadRequest(result.Error);

        return Ok(result.Value);
    }

    // ── Detail ────────────────────────────────────────────────────────────────

    /// <summary>Get the full detail of a single lead.</summary>
    [HttpGet("{id}")]
    [AdminOnly]
    [PermissionRequired("leads.view")]
    public async Task<IActionResult> GetById(
        string id,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetLeadByIdQuery(id), ct);

        if (!result.IsSuccess)
        {
            if (result.Error.Code == "lead_not_found")
                return NotFound(result.Error);
            return BadRequest(result.Error);
        }

        return Ok(result.Value);
    }

    // ── Status Transition ─────────────────────────────────────────────────────

    /// <summary>
    /// Transition a lead's CRM status.
    ///
    /// Valid transitions:
    ///   New → Contacted → Qualified → Converted | Closed
    /// </summary>
    [HttpPut("{id}/status")]
    [AdminOnly]
    [PermissionRequired("leads.update")]
    public async Task<IActionResult> UpdateStatus(
        string id,
        [FromBody] UpdateLeadStatusRequest body,
        CancellationToken ct = default)
    {
        // Decrypt ID
        // Note: the handler receives the raw Guid; the controller decrypts via IIdEncryptionService.
        // However, since this is Host-layer code we keep it simple and route through the handler
        // which already has encryption service injected. We pass a command with encrypted ID and let
        // the handler resolve. For consistency with other controllers, we use a separate DTO approach.

        if (!Enum.TryParse<LeadStatus>(body.Status, ignoreCase: true, out var newStatus))
            return BadRequest(new { error = "invalid_status", message = $"Status '{body.Status}' is not valid." });

        // We need the raw Guid — inject IIdEncryptionService in the controller or resolve in handler.
        // Here we simply pass an encrypted ID and handle it in the handler's overload.
        // Use UpdateLeadStatusByEncryptedIdCommand pattern to keep clean arch.
        var result = await _mediator.Send(
            new UpdateLeadStatusByEncryptedIdCommand(id, newStatus, body.Notes), ct);

        if (!result.IsSuccess)
        {
            if (result.Error.Code == "lead_not_found")
                return NotFound(result.Error);
            return BadRequest(result.Error);
        }

        return Ok(new { success = true });
    }
}

/// <summary>Request body for PUT /leads/{id}/status.</summary>
public sealed record UpdateLeadStatusRequest(
    /// <summary>One of: New, Contacted, Qualified, Converted, Closed</summary>
    string Status,
    string? Notes = null
);
