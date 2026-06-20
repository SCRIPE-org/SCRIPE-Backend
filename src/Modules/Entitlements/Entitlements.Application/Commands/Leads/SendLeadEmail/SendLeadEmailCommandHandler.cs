using System.Text.RegularExpressions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Features.Email;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Entitlements.Application.Commands.Leads.SendLeadEmail;

/// <summary>
/// Sends a branded email from a platform admin to a lead.
///
/// Flow:
///   1. Decrypt the lead ID via IIdEncryptionService.
///   2. Fetch the lead from IPlatformLeadRepository.
///   3. Sanitize the admin-authored HTML body (strip scripts, event handlers).
///   4. Render through ScripeEmailTheme.Page() to apply branded wrapper.
///   5. Strip HTML tags to produce a plain-text fallback.
///   6. Send via _emailSender.ForRole(EmailSenderRole.Sales).
///   7. On failure: persist a Failed LeadCommunicationLog, save, return failure Result.
///   8. On success: persist a Sent LeadCommunicationLog + LeadActivity(EmailSent),
///      commit in a single SaveChangesAsync call, return the log ID.
/// </summary>
public sealed class SendLeadEmailCommandHandler
    : IRequestHandler<SendLeadEmailCommand, Result<Guid>>
{
    private readonly IPlatformLeadRepository _leadRepository;
    private readonly ILeadCommunicationLogRepository _commLogRepository;
    private readonly ILeadActivityRepository _activityRepository;
    private readonly IEmailSender _emailSender;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly ILogger<SendLeadEmailCommandHandler> _logger;

    public SendLeadEmailCommandHandler(
        IPlatformLeadRepository leadRepository,
        ILeadCommunicationLogRepository commLogRepository,
        ILeadActivityRepository activityRepository,
        IEmailSender emailSender,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ITenantUrlResolver urlResolver,
        ILogger<SendLeadEmailCommandHandler> logger)
    {
        _leadRepository     = leadRepository;
        _commLogRepository  = commLogRepository;
        _activityRepository = activityRepository;
        _emailSender        = emailSender;
        _unitOfWork         = unitOfWork;
        _idEncryption       = idEncryption;
        _currentUser        = currentUser;
        _urlResolver        = urlResolver;
        _logger             = logger;
    }

    public async Task<Result<Guid>> Handle(
        SendLeadEmailCommand request,
        CancellationToken ct)
    {
        // ── 1. Decrypt lead ID ─────────────────────────────────────────────────
        var leadId = _idEncryption.Decrypt(request.LeadId);
        if (leadId == Guid.Empty)
            return Error.Validation("lead.invalid_id", "Invalid lead ID.");

        // ── 2. Resolve lead ────────────────────────────────────────────────────
        var lead = await _leadRepository.GetByIdAsync(leadId, ct);
        if (lead is null)
            return Error.NotFound("lead.not_found", "Lead not found.");

        // ── 3. Sanitize admin-authored HTML (strip scripts, event handlers) ────
        var sanitizedBody = EmailHtmlSanitizer.Sanitize(request.BodyHtml);

        // ── 4. Render through ScripeEmailTheme branded wrapper ─────────────────
        var logoUrl = ScripeEmailTheme.LogoUrl(_urlResolver.GetPlatformUrl(string.Empty));
        var bodyHtml = Page(
            title: request.Subject,
            tagline: $"A message for {lead.ContactName} at {lead.CompanyName}",
            contentHtml: sanitizedBody,
            logoUrl: logoUrl,
            rtl: false,
            preheader: request.Subject);

        // ── 5. Plain-text fallback (strip HTML tags, cap at column limit) ───────
        var bodyText = Regex
            .Replace(bodyHtml, "<[^>]+>", " ")
            .Replace("  ", " ")
            .Trim();
        if (bodyText.Length > 8000)
            bodyText = bodyText[..8000];

        // ── 6. Resolve actor info ──────────────────────────────────────────────
        var actorName = _currentUser.IsAuthenticated
            ? (_currentUser.Username ?? "Admin")
            : "Admin";

        var sentByAdminId = (_currentUser.IsAuthenticated && _currentUser.Id.HasValue)
            ? _currentUser.Id.Value
            : Guid.Empty;

        // ── 7. Attempt email send ──────────────────────────────────────────────
        var log = new LeadCommunicationLog
        {
            LeadId          = leadId,
            Subject         = request.Subject,
            BodyHtml        = bodyHtml,
            BodyText        = bodyText,
            SentByAdminId   = sentByAdminId,
            SentByAdminName = actorName,
            RecipientEmail  = lead.Email,
            RecipientName   = lead.ContactName,
            TemplateKey     = request.TemplateKey,
            SenderRole      = EmailSenderRole.Sales,
        };

        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Sales)
                .SendEmailAsync(lead.Email, request.Subject, bodyHtml, ct);

            log.Status = CommunicationLogStatus.Sent;
            log.SentAt = DateTime.UtcNow;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to send email to lead {LeadId} ({Email})",
                leadId, lead.Email);

            log.Status       = CommunicationLogStatus.Failed;
            log.SentAt       = DateTime.UtcNow;
            log.ErrorMessage = ex.Message;

            await _commLogRepository.AddAsync(log, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            return Error.Problem("email.send_failed", "Failed to send email to lead.");
        }

        // ── 8. Persist log + activity in one transaction ───────────────────────
        await _commLogRepository.AddAsync(log, ct);

        await _activityRepository.AddAsync(new LeadActivity
        {
            LeadId       = leadId,
            Type         = LeadActivityType.EmailSent,
            Summary      = $"Email sent: \"{request.Subject}\"",
            Note         = request.TemplateKey is not null
                               ? $"Template: {request.TemplateKey}"
                               : null,
            ActorName    = actorName,
            ActorAdminId = (_currentUser.IsAuthenticated && _currentUser.Id.HasValue)
                               ? _idEncryption.Encrypt(_currentUser.Id.Value)
                               : null,
            OccurredAt   = DateTime.UtcNow,
        }, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Email sent to lead {LeadId} ({Email}) by {Actor}. LogId={LogId}",
            leadId, lead.Email, actorName, log.Id);

        return log.Id;
    }
}
