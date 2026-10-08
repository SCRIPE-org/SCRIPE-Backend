using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Features.Email;
using AstraFlow.Mediator;
using Core.Application.Features.Html;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Emails;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Entitlements.Application.Commands.Leads.UpdateLeadStatus;

/// <summary>Handler for UpdateLeadStatusCommand.</summary>
/// <summary>
/// Represents the UpdateLeadStatusCommandHandler type.
/// </summary>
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
        // â”€â”€ 1. Fetch lead â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        var lead = await _leadRepository.GetByIdAsync(request.LeadId, ct);
        if (lead == null)
            return Error.NotFound("lead_not_found", "Lead not found.");

        var previousStatus = lead.Status;

        // â”€â”€ 2. Update status â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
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

        // â”€â”€ 3. Activity log â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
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

        // â”€â”€ 4. Optional email notification â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        if (request.SendNotification)
        {
            await SendStatusNotificationAsync(lead, request, ct);
        }

        // â”€â”€ 5. Persist â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }

    // â”€â”€ Email notification â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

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
            // Non-fatal â€” status update already persisted above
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
            var safeSubject = H(request.EmailSubjectOverride);
            var sanitizedBody = HtmlAllowlistSanitizer.SanitizeEmail(request.EmailBodyOverride);

            // No resolved lead locale is available yet (see rtl note on the shared-builder call
            // below); the override shell matches that same default until one is threaded through.
            var bodyHtml = Page(
                title: safeSubject,
                tagline: $"An update for {H(lead.ContactName)} at {H(lead.CompanyName)}",
                contentHtml: sanitizedBody,
                logoUrl: logoUrl,
                rtl: false,
                preheader: safeSubject);

            return (request.EmailSubjectOverride, bodyHtml);
        }

        // TODO: PlatformLead carries no language/locale field today, so rtl is hardcoded false
        // here rather than resolved per lead. Thread a real value through once one exists.
        var (defaultSubject, _, defaultBodyHtml) = LeadStatusEmailTemplates.Build(lead, request.NewStatus, logoUrl, rtl: false);
        return (defaultSubject, defaultBodyHtml);
    }

    private static string StripHtml(string html) =>
        System.Text.RegularExpressions.Regex.Replace(html, "<[^>]+>", string.Empty).Trim();
}
