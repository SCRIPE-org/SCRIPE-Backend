using System.Net;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Entitlements.Application.Commands.Leads.AssignLead;

/// <summary>
/// Assigns or unassigns a sales lead to an admin user.
///
/// Flow:
///   1. Decrypt + validate the lead ID.
///   2. If AdminId is provided, decrypt it to a Guid.
///   3. Update AssignedToAdminId (null = unassign).
///   4. Log an Assigned activity entry.
///   5. Save via UoW.
/// </summary>
public sealed class AssignLeadCommandHandler
    : IRequestHandler<AssignLeadCommand, Result>
{
    private readonly IPlatformLeadRepository _leadRepository;
    private readonly ILeadActivityRepository _activityRepository;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAdminInfoResolver _adminInfoResolver;
    private readonly ICurrentUser _currentUser;
    private readonly IEmailSender _emailSender;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly ILogger<AssignLeadCommandHandler> _logger;

    public AssignLeadCommandHandler(
        IPlatformLeadRepository leadRepository,
        ILeadActivityRepository activityRepository,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IAdminInfoResolver adminInfoResolver,
        ICurrentUser currentUser,
        IEmailSender emailSender,
        ITenantUrlResolver urlResolver,
        ILogger<AssignLeadCommandHandler> logger)
    {
        _leadRepository = leadRepository;
        _activityRepository = activityRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _adminInfoResolver = adminInfoResolver;
        _currentUser = currentUser;
        _emailSender = emailSender;
        _urlResolver = urlResolver;
        _logger = logger;
    }

    public async Task<Result> Handle(
        AssignLeadCommand request,
        CancellationToken ct)
    {
        // ── 1. Resolve lead ────────────────────────────────────────────────────
        var decryptedLeadId = _idEncryption.TryDecrypt(request.LeadId);
        if (decryptedLeadId is null || decryptedLeadId == Guid.Empty)
            return Error.Validation("invalid_lead_id", "Invalid lead ID.");
        var leadId = decryptedLeadId.Value;

        var lead = await _leadRepository.GetByIdAsync(leadId, ct);
        if (lead == null)
            return Error.NotFound("lead_not_found", "Lead not found.");

        // ── 2. Resolve admin ID ────────────────────────────────────────────────
        Guid? adminId = null;
        AdminBasicInfo? assignee = null;
        if (!string.IsNullOrWhiteSpace(request.AdminId))
        {
            adminId = _idEncryption.TryDecrypt(request.AdminId);
            if (adminId is null || adminId == Guid.Empty)
                return Error.Validation("invalid_admin_id", "Invalid admin ID.");

            assignee = await _adminInfoResolver.GetAccessibleActiveAdminAsync(
                adminId.Value,
                "admins.view",
                ct);

            if (assignee is null)
            {
                return Error.Validation(
                    "admin_not_assignable",
                    "Select an active admin within your accessible organization scope.");
            }
        }

        var previousAdminId = lead.AssignedToAdminId;

        // ── 3. Update assignment ───────────────────────────────────────────────
        lead.AssignedToAdminId = adminId;

        await _leadRepository.UpdateAsync(lead, ct);

        // ── 4. Log activity ────────────────────────────────────────────────────
        var actorName = _currentUser.IsAuthenticated
            ? (_currentUser.Username ?? "Admin")
            : "System";

        var summary = assignee is not null
            ? $"Lead assigned to {assignee.DisplayName} ({assignee.Username}) by {actorName}"
            : $"Lead unassigned (cleared) by {actorName}";

        await _activityRepository.AddAsync(new LeadActivity
        {
            LeadId = leadId,
            Type = LeadActivityType.Assigned,
            Summary = summary,
            Note = request.Note?.Trim(),
            ActorName = actorName,
            ActorAdminId = (_currentUser.IsAuthenticated && _currentUser.Id.HasValue)
                ? _idEncryption.Encrypt(_currentUser.Id.Value)
                : null,
            OccurredAt = DateTime.UtcNow,
        }, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Lead {LeadId} assignment changed from {OldAdmin} to {NewAdmin} by {Actor}",
            leadId, previousAdminId, adminId, actorName);

        if (assignee is not null && previousAdminId != adminId)
            await SendAssignmentEmailAsync(lead, assignee, actorName, request.Note, ct);

        return Result.Success();
    }

    private async Task SendAssignmentEmailAsync(
        PlatformLead lead,
        AdminBasicInfo assignee,
        string actorName,
        string? note,
        CancellationToken ct)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(assignee.Email))
            {
                _logger.LogWarning(
                    "Lead {LeadId} assigned to admin {AdminId}, but no email address is available for notification",
                    lead.Id,
                    assignee.Id);
                return;
            }

            var leadsUrl = _urlResolver.GetPlatformUrl("entitlements/leads");
            var logoUrl = ScripeEmailTheme.LogoUrl(_urlResolver.GetPlatformUrl(""));
            var subject = $"Lead assigned: {lead.CompanyName}";
            var body = BuildAssignmentEmail(lead, assignee, actorName, note, leadsUrl, logoUrl);

            await _emailSender
                .ForRole(EmailSenderRole.Sales)
                .SendEmailAsync(assignee.Email, subject, body, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to send lead assignment email for Lead {LeadId} to Admin {AdminId}",
                lead.Id,
                assignee.Id);
        }
    }

    private static string BuildAssignmentEmail(
        PlatformLead lead,
        AdminBasicInfo assignee,
        string actorName,
        string? note,
        string leadsUrl,
        string? logoUrl)
    {
        var safeAssignee = Html(assignee.DisplayName);
        var safeActor = Html(actorName);
        var safeCompany = Html(lead.CompanyName);
        var safeContact = Html(lead.ContactName);
        var safeEmail = Html(lead.Email);
        var safePhone = Html(string.IsNullOrWhiteSpace(lead.Phone) ? "Not provided" : lead.Phone);
        var safeEdition = Html(string.IsNullOrWhiteSpace(lead.EditionKey) ? "Not specified" : lead.EditionKey);
        var safeRequestedAt = Html(lead.RequestedAt.ToString("yyyy-MM-dd HH:mm 'UTC'"));

        var rows = Rows(
            Row("Company", safeCompany),
            Row("Contact", safeContact),
            Row("Email", safeEmail),
            Row("Phone", safePhone),
            Row("Interested plan", safeEdition),
            Row("Requested", safeRequestedAt));

        var noteHtml = string.IsNullOrWhiteSpace(note)
            ? string.Empty
            : Callout(
                $"<strong>Assignment note:</strong><br />{Html(note.Trim())}",
                EmailTone.Info);

        var content = string.Concat(
            P($"Hi {Strong(safeAssignee)},"),
            P($"{Strong(safeActor)} assigned a sales lead to you for follow-up."),
            Card(rows, "Lead details"),
            noteHtml,
            Button(leadsUrl, "Open Sales Leads"),
            Muted("Please follow up from the SCRIPE admin panel so the activity timeline stays complete."));

        return Page(
            "Lead assigned to you",
            "A sales lead is ready for follow-up.",
            content,
            logoUrl,
            preheader: $"{safeCompany} was assigned to you for follow-up.");
    }

    private static string Html(string? value) =>
        WebUtility.HtmlEncode(value ?? string.Empty) ?? string.Empty;
}
