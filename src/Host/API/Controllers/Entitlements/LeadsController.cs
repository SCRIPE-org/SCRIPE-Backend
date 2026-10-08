using API.Extensions;
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Leads.AssignLead;
using Entitlements.Application.Commands.Leads.BulkUpdateLeadStatus;
using Entitlements.Application.Commands.Leads.ConvertLeadToTenant;
using Entitlements.Application.Commands.Leads.CreateLead;
using Entitlements.Application.Commands.Leads.AddLeadNote;
using Entitlements.Application.Commands.Leads.SendLeadEmail;
using Entitlements.Application.Commands.Leads.UpdateLeadStatus;
using Entitlements.Application.DTOs.Leads;
using Entitlements.Application.Queries.Leads;
using Entitlements.Application.Queries.Leads.GetLeadActivity;
using Entitlements.Application.Queries.Leads.GetLeadCommunicationLogs;
using Entitlements.Application.Queries.Leads.GetEditionsForConversion;
using Entitlements.Application.Queries.Leads.GetEditionFeaturesForConversion;
using Entitlements.Application.Queries.Leads.GetLeadStatusEmailPreview;
using Entitlements.Domain.Entities;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.ComponentModel.DataAnnotations;

namespace API.Controllers;

/// <summary>
/// Admin API for managing platform sales leads.
///
/// Endpoints:
///   GET    /api/v1/leads                        â†’ Paginated list with filter/search
///   GET    /api/v1/leads/{id}                   â†’ Full lead detail
///   GET    /api/v1/leads/{id}/activity          â†’ Ordered activity timeline
///   POST   /api/v1/leads                        â†’ Admin-created lead (Source=Admin)
///   POST   /api/v1/leads/bulk-status            â†’ Bulk update status on multiple leads
///   PUT    /api/v1/leads/{id}/status            â†’ Transition CRM status
///   PUT    /api/v1/leads/{id}/assign            â†’ Assign lead to an admin
///   POST   /api/v1/leads/{id}/convert-to-tenant â†’ Convert lead into live tenant
///   DELETE /api/v1/leads/{id}                   â†’ Soft-delete a lead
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
    private readonly IIdEncryptionService _idEncryption;

    public LeadsController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    // â”€â”€ Admin Create Lead â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Create a new sales lead from the admin CRM panel.
    /// Sets Source = Admin. Skips daily cap and deduplication checks.
    /// </summary>
    [HttpPost]
    [AdminOnly]
    [PermissionRequired("leads.create")]
    public async Task<IActionResult> CreateLead(
        [FromBody] CreateLeadRequest body,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new CreateLeadCommand(
                CompanyName: body.CompanyName,
                ContactName: body.ContactName,
                Email: body.Email,
                Phone: body.Phone,
                EditionKey: body.EditionKey,
                Message: body.Message,
                Notes: body.Notes,
                BusinessType: body.BusinessType,
                TeamSize: body.TeamSize,
                PrimaryPriority: body.PrimaryPriority
            ), ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Created($"api/v1/leads/{result.Value}", new { id = result.Value });
    }

    // â”€â”€ List â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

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
            return this.ErrorResult(result.Error);

        return Ok(result.Value);
    }

    // â”€â”€ Detail â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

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
            return this.ErrorResult(result.Error);

        return Ok(result.Value);
    }

    // â”€â”€ Status Transition â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Transition a lead's CRM status.
    ///
    /// Valid transitions:
    ///   New â†’ Contacted â†’ Qualified â†’ Converted | Closed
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

        // We need the raw Guid â€” inject IIdEncryptionService in the controller or resolve in handler.
        // Here we simply pass an encrypted ID and handle it in the handler's overload.
        // Use UpdateLeadStatusByEncryptedIdCommand pattern to keep clean arch.
        var result = await _mediator.Send(
            new UpdateLeadStatusByEncryptedIdCommand(
                id,
                newStatus,
                body.Notes,
                body.SendNotification,
                body.EmailSubjectOverride,
                body.EmailBodyOverride), ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(new { success = true });
    }

    // â”€â”€ Assign Lead â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Assign a lead to a specific admin (or unassign by passing null adminId).
    /// Logs an Assigned activity entry on the lead.
    /// </summary>
    [HttpPut("{id}/assign")]
    [AdminOnly]
    [PermissionRequired("leads.assign")]
    public async Task<IActionResult> AssignLead(
        string id,
        [FromBody] AssignLeadRequest body,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new AssignLeadCommand(id, body.AdminId, body.Note), ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(new { success = true });
    }

    // â”€â”€ Convert to Tenant â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Convert a qualified lead into a live tenant + admin user.
    ///
    /// Returns the tenant ID, admin setup URL, and subscription ID on success.
    /// The admin should share the setup URL with the prospect so they can set their password.
    /// </summary>
    [HttpPost("{id}/convert-to-tenant")]
    [AdminOnly]
    [PermissionRequired("leads.convert")]      // CRM: can view/manage leads
    [PermissionRequired("tenants.create")]     // security: also requires tenant-creation privilege
    public async Task<IActionResult> ConvertToTenant(
        string id,
        [FromBody] ConvertLeadToTenantRequest body,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new ConvertLeadToTenantCommand(
                LeadId: id,
                EditionId: body.EditionId,
                TenantCode: body.TenantCode,
                AdminEmail: body.AdminEmail,
                SubscriptionType: body.SubscriptionType,
                Currency: body.Currency,
                ConversionNote: body.ConversionNote,
                NegotiatedAmount: body.NegotiatedAmount,
                NegotiatedCurrency: body.NegotiatedCurrency
            ), ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(result.Value);
    }

    // â”€â”€ Add Note â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Add a standalone internal note to a lead's activity timeline
    /// without changing its CRM status.
    /// </summary>
    [HttpPost("{id}/notes")]
    [AdminOnly]
    [PermissionRequired("leads.update")]
    public async Task<IActionResult> AddNote(
        string id,
        [FromBody] AddLeadNoteRequest body,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new AddLeadNoteCommand(id, body.Note), ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(new { success = true });
    }

    // â”€â”€ Send Email â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>Send a branded email to a lead from the admin panel.</summary>
    [HttpPost("{id}/send-email")]
    [PermissionRequired("leads.send_email")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> SendLeadEmail(
        string id,
        [FromBody] SendLeadEmailRequest request,
        CancellationToken ct = default)
    {
        var command = new SendLeadEmailCommand(id, request.Subject, request.BodyHtml, request.TemplateKey);
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(new { logId = _idEncryption.Encrypt(result.Value) });
    }

    // â”€â”€ Communication Logs â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>Get the email communication log for a lead (newest first).</summary>
    [HttpGet("{id}/communications")]
    [PermissionRequired("leads.view")]
    [ProducesResponseType(typeof(IReadOnlyList<LeadCommunicationLogResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetLeadCommunications(
        string id,
        CancellationToken ct = default)
    {
        var query = new GetLeadCommunicationLogsQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    // â”€â”€ Soft Delete â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>Soft-delete a lead (moves to recycle bin / hidden from list).</summary>
    [HttpDelete("{id}")]
    [AdminOnly]
    [PermissionRequired("leads.delete")]
    public async Task<IActionResult> DeleteLead(
        string id,
        CancellationToken ct = default)
    {
        // For now dispatch UpdateStatus to Closed to simulate soft delete
        // TODO: Add a dedicated SoftDeleteLeadCommand when lead_recycle_bin feature is built
        var result = await _mediator.Send(
            new UpdateLeadStatusByEncryptedIdCommand(id, LeadStatus.Closed, "Deleted by admin."), ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(new { success = true });
    }

    // â”€â”€ Bulk Status Update â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Bulk-update the CRM status of multiple leads in one request.
    /// Returns a summary of updated / not-found / skipped counts.
    /// Converted leads are protected and will be counted as skipped.
    /// Max 100 lead IDs per call.
    /// </summary>
    [HttpPost("bulk-status")]
    [AdminOnly]
    [PermissionRequired("leads.update")]
    public async Task<IActionResult> BulkUpdateStatus(
        [FromBody] BulkLeadsStatusRequest body,
        CancellationToken ct = default)
    {
        if (body.LeadIds == null || body.LeadIds.Count == 0)
            return BadRequest(new { error = "no_ids", message = "At least one lead ID is required." });

        if (!Enum.TryParse<LeadStatus>(body.Status, ignoreCase: true, out var newStatus))
            return BadRequest(new { error = "invalid_status", message = $"Status '{body.Status}' is not valid." });

        var result = await _mediator.Send(
            new BulkUpdateLeadStatusCommand(body.LeadIds, newStatus, body.Notes), ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(result.Value);
    }

    // â”€â”€ Activity Timeline â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Get the ordered activity timeline for a lead (oldest first).
    /// Each entry records a status change, note, assignment, or conversion.
    /// </summary>
    [HttpGet("{id}/activity")]
    [AdminOnly]
    [PermissionRequired("leads.view")]
    public async Task<IActionResult> GetActivity(string id, CancellationToken ct)
    {
        var result = await _mediator.Send(new GetLeadActivityQuery(id), ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(result.Value);
    }

    // â”€â”€ Conversion Wizard: Edition Catalog â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Returns all active system editions available for lead-to-tenant conversion.
    /// Used by the conversion wizard step 1 (Review &amp; Edition Selection).
    /// Includes pricing and whether the edition requires negotiation (IsContactSalesOnly).
    /// </summary>
    [HttpGet("conversion/editions")]
    [AdminOnly]
    [PermissionRequired("leads.convert")]
    public async Task<IActionResult> GetEditionsForConversion(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetEditionsForConversionQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // â”€â”€ Conversion Wizard: Edition Features â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Returns all configurable features for a specific edition.
    /// Used by the conversion wizard step 3 (Configure Features &amp; Quotas).
    /// Excludes marketing-only and system-only (IsVisibleInUI=false) features.
    /// </summary>
    [HttpGet("conversion/editions/{editionId}/features")]
    [AdminOnly]
    [PermissionRequired("leads.convert")]
    public async Task<IActionResult> GetEditionFeaturesForConversion(
        string editionId,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetEditionFeaturesForConversionQuery(editionId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // â”€â”€ Close Lead â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Close a lead (CRM action â€” marks as Closed, preserves audit history).
    /// This is the preferred action over DELETE. Closed leads are hidden from
    /// the default list view but remain in the database for audit purposes.
    /// </summary>
    [HttpPost("{id}/close")]
    [AdminOnly]
    [PermissionRequired("leads.update")]
    public async Task<IActionResult> CloseLead(
        string id,
        [FromBody] CloseLeadRequest? body = null,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new UpdateLeadStatusByEncryptedIdCommand(id, LeadStatus.Closed,
                body?.Reason ?? "Closed by admin."), ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(new { success = true });
    }

    // â”€â”€ Status Email Preview â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Returns the default branded HTML email template for a given target status transition.
    /// Admins can preview, edit subject/body, and optionally send when changing lead status.
    /// </summary>
    [HttpGet("{id}/status-email-preview")]
    [AdminOnly]
    [PermissionRequired("leads.view")]
    public async Task<IActionResult> GetStatusEmailPreview(
        string id,
        [FromQuery] string targetStatus,
        CancellationToken ct = default)
    {
        if (!Enum.TryParse<LeadStatus>(targetStatus, ignoreCase: true, out var parsedStatus))
            return BadRequest(new { error = "invalid_status", message = $"Status '{targetStatus}' is not valid." });

        var result = await _mediator.Send(new GetLeadStatusEmailPreviewQuery(id, parsedStatus), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}

/// <summary>Request body for PUT /leads/{id}/status.</summary>
/// <summary>
/// Represents the UpdateLeadStatusRequest type.
/// </summary>
public sealed record UpdateLeadStatusRequest(
    // One of: New, Contacted, Qualified, Converted, Closed
    string Status,
    string? Notes = null,
    bool SendNotification = false,
    string? EmailSubjectOverride = null,
    string? EmailBodyOverride = null
);

/// <summary>Request body for POST /leads/{id}/close.</summary>
/// <summary>
/// Represents the CloseLeadRequest type.
/// </summary>
public sealed record CloseLeadRequest(
    // Optional reason for closing the lead. Stored in activity log.
    string? Reason = null
);

/// <summary>Request body for POST /leads/{id}/convert-to-tenant.</summary>
/// <summary>
/// Represents the ConvertLeadToTenantRequest type.
/// </summary>
public sealed record ConvertLeadToTenantRequest(
    // Encrypted edition ID to assign. Null = resolve from lead's EditionKey.
    string? EditionId = null,
    // Tenant slug. Null = auto-generated from company name.
    string? TenantCode = null,
    // Admin email. Null = use lead email.
    string? AdminEmail = null,
    // Monthly | Yearly | Lifetime. Null = edition default.
    string? SubscriptionType = null,
    // Currency code (e.g. USD). Null = USD.
    string? Currency = null,
    // Optional note logged on the lead upon conversion.
    string? ConversionNote = null,
    // Enterprise custom price (e.g. 12000). Null = standard edition price.
    decimal? NegotiatedAmount = null,
    // Currency for the negotiated amount (e.g. "USD", "EUR"). Null = falls back to Currency.
    string? NegotiatedCurrency = null
);

/// <summary>Request body for POST /leads (admin-created lead).</summary>
/// <summary>
/// Represents the CreateLeadRequest type.
/// </summary>
public sealed record CreateLeadRequest(
    string CompanyName,
    string ContactName,
    string Email,
    string? Phone = null,
    string? EditionKey = null,
    string? Message = null,
    string? Notes = null,
    string? BusinessType = null,
    string? TeamSize = null,
    string? PrimaryPriority = null
);

/// <summary>Request body for POST /leads/{id}/notes.</summary>
/// <summary>
/// Represents the AddLeadNoteRequest type.
/// </summary>
public sealed record AddLeadNoteRequest(string Note);

/// <summary>Request body for POST /leads/{id}/send-email.</summary>
/// <summary>
/// Represents the SendLeadEmailRequest type.
/// </summary>
public sealed record SendLeadEmailRequest(
    [Required][MaxLength(500)] string Subject,
    [Required][MinLength(10)] string BodyHtml,
    string? TemplateKey = null
);

/// <summary>Request body for PUT /leads/{id}/assign.</summary>
/// <summary>
/// Represents the AssignLeadRequest type.
/// </summary>
public sealed record AssignLeadRequest(
    // Encrypted admin ID. Null = unassign.
    string? AdminId = null,
    string? Note = null
);

/// <summary>Request body for POST /leads/bulk-status.</summary>
/// <summary>
/// Represents the BulkLeadsStatusRequest type.
/// </summary>
public sealed record BulkLeadsStatusRequest(
    // List of encrypted lead IDs (max 100).
    IReadOnlyList<string> LeadIds,
    // Target status: New | Contacted | Qualified | Closed
    string Status,
    // Optional note appended to each lead's activity log.
    string? Notes = null
);
