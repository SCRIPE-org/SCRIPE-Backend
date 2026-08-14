using System.Net;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Features.Email;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Entitlements.Application.Commands.Leads.UpdateLeadStatus;

/// <summary>Handler for UpdateLeadStatusCommand.</summary>
public sealed class UpdateLeadStatusCommandHandler
    : IRequestHandler<UpdateLeadStatusCommand, Result>
{
    private readonly IPlatformLeadRepository _leadRepository;
    private readonly ILeadCommunicationLogRepository _commLogRepository;
    private readonly ILeadActivityRepository _activityRepository;
    private readonly IEmailSender _emailSender;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly ILogger<UpdateLeadStatusCommandHandler> _logger;

    public UpdateLeadStatusCommandHandler(
        IPlatformLeadRepository leadRepository,
        ILeadCommunicationLogRepository commLogRepository,
        ILeadActivityRepository activityRepository,
        IEmailSender emailSender,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ITenantUrlResolver urlResolver,
        ILogger<UpdateLeadStatusCommandHandler> logger)
    {
        _leadRepository = leadRepository;
        _commLogRepository = commLogRepository;
        _activityRepository = activityRepository;
        _emailSender = emailSender;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _urlResolver = urlResolver;
        _logger = logger;
    }

    public async Task<Result> Handle(UpdateLeadStatusCommand request, CancellationToken ct)
    {
        // ── 1. Fetch lead ──────────────────────────────────────────────────────
        var lead = await _leadRepository.GetByIdAsync(request.LeadId, ct);
        if (lead == null)
            return Error.NotFound("lead_not_found", "Lead not found.");

        var previousStatus = lead.Status;

        // ── 2. Update status ──────────────────────────────────────────────────
        lead.Status = request.NewStatus;

        if (!string.IsNullOrWhiteSpace(request.Notes))
        {
            var timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm");
            var existing = lead.Notes ?? string.Empty;
            lead.Notes = string.IsNullOrEmpty(existing)
                ? $"[{timestamp}] {request.Notes.Trim()}"
                : $"{existing}\n[{timestamp}] {request.Notes.Trim()}";
        }

        if (request.NewStatus == LeadStatus.Converted)
            lead.ConvertedAt ??= DateTime.UtcNow;

        await _leadRepository.UpdateAsync(lead, ct);

        // ── 3. Activity log ───────────────────────────────────────────────────
        var activityType = request.NewStatus == LeadStatus.Closed
            ? LeadActivityType.Closed
            : LeadActivityType.StatusChanged;

        await _activityRepository.AddAsync(new LeadActivity
        {
            LeadId = lead.Id,
            Type = activityType,
            Summary = $"Status changed from {previousStatus} to {request.NewStatus}",
            Note = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            FromStatus = previousStatus,
            ToStatus = request.NewStatus,
            ActorAdminId = (_currentUser.IsAuthenticated && _currentUser.Id.HasValue)
                ? _idEncryption.Encrypt(_currentUser.Id.Value)
                : null,
            ActorName = _currentUser.IsAuthenticated ? (_currentUser.Username ?? "Admin") : "System",
            OccurredAt = DateTime.UtcNow,
        }, ct);

        // ── 4. Optional email notification ────────────────────────────────────
        if (request.SendNotification)
        {
            await SendStatusNotificationAsync(lead, request, ct);
        }

        // ── 5. Persist ────────────────────────────────────────────────────────
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }

    // ── Email notification ────────────────────────────────────────────────────

    private async Task SendStatusNotificationAsync(
        PlatformLead lead,
        UpdateLeadStatusCommand request,
        CancellationToken ct)
    {
        try
        {
            var logoUrl = ScripeEmailTheme.LogoUrl(_urlResolver.GetPlatformUrl(string.Empty));
            var (subject, bodyHtml) = BuildStatusEmail(lead, request, logoUrl);

            await _emailSender.ForRole(EmailSenderRole.Sales).SendEmailAsync(
                recipient: lead.Email,
                subject: subject,
                body: bodyHtml,
                cancellationToken: ct);

            // Log success
            await _commLogRepository.AddAsync(new LeadCommunicationLog
            {
                LeadId = lead.Id,
                Subject = subject,
                BodyHtml = bodyHtml,
                BodyText = StripHtml(bodyHtml),
                RecipientEmail = lead.Email,
                RecipientName = lead.ContactName,
                SentByAdminId = (_currentUser.IsAuthenticated && _currentUser.Id.HasValue)
                    ? _currentUser.Id.Value
                    : Guid.Empty,
                SentByAdminName = _currentUser.IsAuthenticated ? (_currentUser.Username ?? "System") : "System",
                Status = CommunicationLogStatus.Sent,
                TemplateKey = $"lead-status-{request.NewStatus.ToString().ToLower()}",
                SentAt = DateTime.UtcNow,
            }, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to send status notification email to lead {LeadId} ({Email}) for status {Status}",
                lead.Id, lead.Email, request.NewStatus);
            // Non-fatal — status update already persisted above
        }
    }

    private static (string subject, string bodyHtml) BuildStatusEmail(
        PlatformLead lead,
        UpdateLeadStatusCommand request,
        string? logoUrl)
    {
        // Use admin override if provided
        if (!string.IsNullOrWhiteSpace(request.EmailSubjectOverride) &&
            !string.IsNullOrWhiteSpace(request.EmailBodyOverride))
        {
            // The override round-trips the lead-supplied preview through the admin UI, so it
            // is never trusted: the body goes through the sanitizer and the branded shell, and
            // the subject is encoded before it reaches the HTML title/preheader.
            var safeSubject = Html(request.EmailSubjectOverride);
            var sanitizedBody = EmailHtmlSanitizer.Sanitize(request.EmailBodyOverride);

            var bodyHtml = Page(
                title: safeSubject,
                tagline: $"An update for {Html(lead.ContactName)} at {Html(lead.CompanyName)}",
                contentHtml: sanitizedBody,
                logoUrl: logoUrl,
                rtl: false,
                preheader: safeSubject);

            return (request.EmailSubjectOverride, bodyHtml);
        }

        return request.NewStatus switch
        {
            LeadStatus.Contacted => BuildContactedEmail(lead, logoUrl),
            LeadStatus.Qualified => BuildQualifiedEmail(lead, logoUrl),
            LeadStatus.Converted => BuildConvertedEmail(lead, logoUrl),
            LeadStatus.Closed => BuildClosedEmail(lead, logoUrl),
            _ => BuildGenericEmail(lead, request.NewStatus.ToString(), logoUrl),
        };
    }

    private static (string, string) BuildContactedEmail(PlatformLead lead, string? logoUrl)
    {
        var safeCompany = Html(lead.CompanyName);
        var safeContact = Html(lead.ContactName);

        // Returned raw for the SMTP subject header; encoded only where it enters HTML.
        var subject = $"We've received your inquiry — {lead.CompanyName}";
        var content = $"""
            <p style="margin:0 0 16px 0;">Hi {safeContact},</p>
            <p style="margin:0 0 16px 0;">
                Thank you for reaching out to us about <strong>{safeCompany}</strong>.
                We've received your inquiry and a member of our sales team will be in touch with you shortly.
            </p>
            <p style="margin:0 0 16px 0;">
                In the meantime, feel free to reply to this email if you have any questions.
            </p>
            <p style="margin:0;">Best regards,<br/>The Sales Team</p>
            """;
        return (subject, Page(title: Html(subject), tagline: "We've got your message", contentHtml: content,
            logoUrl: logoUrl, rtl: false, preheader: $"We received your inquiry from {safeCompany}."));
    }

    private static (string, string) BuildQualifiedEmail(PlatformLead lead, string? logoUrl)
    {
        var safeCompany = Html(lead.CompanyName);
        var safeContact = Html(lead.ContactName);

        var subject = $"Next steps for {lead.CompanyName}";
        var content = $"""
            <p style="margin:0 0 16px 0;">Hi {safeContact},</p>
            <p style="margin:0 0 16px 0;">
                Great news! We've reviewed your inquiry from <strong>{safeCompany}</strong>
                and our team has qualified your account for the next phase of our onboarding process.
            </p>
            <p style="margin:0 0 16px 0;">
                A dedicated account representative will contact you soon to discuss your requirements
                in detail and walk you through the best solution for your needs.
            </p>
            <p style="margin:0;">Best regards,<br/>The Sales Team</p>
            """;
        return (subject, Page(title: Html(subject), tagline: "You've been qualified", contentHtml: content,
            logoUrl: logoUrl, rtl: false, preheader: $"Great news for {safeCompany} — you've been qualified."));
    }

    private static (string, string) BuildConvertedEmail(PlatformLead lead, string? logoUrl)
    {
        var safeCompany = Html(lead.CompanyName);
        var safeContact = Html(lead.ContactName);

        var subject = $"Welcome aboard, {lead.CompanyName}!";
        var content = $"""
            <p style="margin:0 0 16px 0;">Hi {safeContact},</p>
            <p style="margin:0 0 16px 0;">
                We're thrilled to officially welcome <strong>{safeCompany}</strong> to our platform!
            </p>
            <p style="margin:0 0 16px 0;">
                Your account has been set up and is ready to go. You should receive a separate
                email with your account setup link to get started.
            </p>
            <p style="margin:0 0 16px 0;">
                If you have any questions during onboarding, our support team is here to help.
            </p>
            <p style="margin:0;">Welcome to the team!<br/>The Sales Team</p>
            """;
        return (subject, Page(title: Html(subject), tagline: "Your account is ready — let's get started", contentHtml: content,
            logoUrl: logoUrl, rtl: false, preheader: $"Welcome {safeContact}! Your {safeCompany} account is live and ready."));
    }

    private static (string, string) BuildClosedEmail(PlatformLead lead, string? logoUrl)
    {
        var safeCompany = Html(lead.CompanyName);
        var safeContact = Html(lead.ContactName);

        var subject = $"An update on your inquiry — {lead.CompanyName}";
        var content = $"""
            <p style="margin:0 0 16px 0;">Hi {safeContact},</p>
            <p style="margin:0 0 16px 0;">
                Thank you for your interest in our platform. After careful consideration,
                we're closing the inquiry from <strong>{safeCompany}</strong> at this time.
            </p>
            <p style="margin:0 0 16px 0;">
                We appreciate you taking the time to connect with us and would love to hear from
                you again in the future if your needs change.
            </p>
            <p style="margin:0;">Best regards,<br/>The Sales Team</p>
            """;
        return (subject, Page(title: Html(subject), tagline: "An update from our team", contentHtml: content,
            logoUrl: logoUrl, rtl: false, preheader: $"Update on your inquiry from {safeCompany}."));
    }

    private static (string, string) BuildGenericEmail(PlatformLead lead, string statusName, string? logoUrl)
    {
        var safeCompany = Html(lead.CompanyName);
        var safeContact = Html(lead.ContactName);
        var safeStatus = Html(statusName);

        var subject = $"An update on your inquiry — {lead.CompanyName}";
        var content = $"""
            <p style="margin:0 0 16px 0;">Hi {safeContact},</p>
            <p style="margin:0 0 16px 0;">
                We wanted to provide an update regarding your inquiry from <strong>{safeCompany}</strong>.
                Your status has been updated to <strong>{safeStatus}</strong>.
            </p>
            <p style="margin:0 0 16px 0;">Our team will be in touch with more details shortly.</p>
            <p style="margin:0;">Best regards,<br/>The Sales Team</p>
            """;
        return (subject, Page(title: Html(subject), tagline: "An update from our team", contentHtml: content,
            logoUrl: logoUrl, rtl: false, preheader: $"Status update for {safeCompany}: {safeStatus}."));
    }

    private static string StripHtml(string html) =>
        System.Text.RegularExpressions.Regex.Replace(html, "<[^>]+>", string.Empty).Trim();

    private static string Html(string? value) =>
        WebUtility.HtmlEncode(value ?? string.Empty) ?? string.Empty;
}
