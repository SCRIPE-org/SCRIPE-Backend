using System.Text.RegularExpressions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Application.Features.Email.Commands;

/// <summary>
/// Settings for manual email delay. Bound from appsettings "Email" section.
/// </summary>
public sealed class ManualEmailSettings
{
    public const string SectionName = "Email";

    /// <summary>
    /// Number of minutes to delay manual email sends (default 5).
    /// Set to 0 to send immediately.
    /// </summary>
    public int ManualEmailDelayMinutes { get; set; } = 5;
}

// ═══════════════════════════════════════════════════════════
// Command
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Send a manual email from the admin panel.
/// Supports: picking an admin/user recipient, using a template or freeform, and logging.
/// Emails are deferred by a configurable delay (default 5 min) to allow cancellation.
/// </summary>
public sealed record SendManualEmailCommand(
    string RecipientType,
    string? RecipientId,
    string RecipientEmail,
    string? TemplateKey,
    string Subject,
    string Body,
    Dictionary<string, object>? TemplatePlaceholders,
    /// <summary>
    /// Optional: exact UTC date/time to send. If null, uses the configured delay.
    /// </summary>
    DateTime? ScheduledAt = null,
    /// <summary>
    /// Optional: list of attachment URLs (uploaded via /api/v1/email/upload-attachment).
    /// </summary>
    List<string>? Attachments = null,
    /// <summary>
    /// Optional: HTML signature block appended to the email body before sending.
    /// </summary>
    string? SignatureHtml = null,
    /// <summary>
    /// Optional: CC recipients (email addresses).
    /// </summary>
    List<string>? Cc = null,
    /// <summary>
    /// Optional: BCC recipients (email addresses).
    /// </summary>
    List<string>? Bcc = null
) : ICommand<string>;

// ═══════════════════════════════════════════════════════════
// Handler
// ═══════════════════════════════════════════════════════════

public sealed class SendManualEmailCommandHandler : ICommandHandler<SendManualEmailCommand, string>
{
    private readonly IIdEncryptionService _idEncryption;
    private readonly ITemplateRenderer _templateRenderer;
    private readonly ISentEmailLogRepository _logRepo;
    private readonly IMessageTemplateRepository _templateRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ILogger<SendManualEmailCommandHandler> _logger;
    private readonly ManualEmailSettings _emailSettings;

    public SendManualEmailCommandHandler(
        IIdEncryptionService idEncryption,
        ITemplateRenderer templateRenderer,
        ISentEmailLogRepository logRepo,
        IMessageTemplateRepository templateRepo,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ILogger<SendManualEmailCommandHandler> logger,
        IOptions<ManualEmailSettings> emailSettings
    )
    {
        _idEncryption = idEncryption;
        _templateRenderer = templateRenderer;
        _logRepo = logRepo;
        _templateRepo = templateRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _logger = logger;
        _emailSettings = emailSettings.Value;
    }

    public async Task<Result<string>> Handle(SendManualEmailCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.RecipientEmail))
            return Error.Validation(_l.Required("recipientEmail"));

        if (string.IsNullOrWhiteSpace(request.Subject))
            return Error.Validation(_l.Required("subject"));

        if (!_currentUser.IsAuthenticated || _currentUser.Id == null)
            return Error.Forbidden(_l["email.mustBeAuthenticated"]);

        // Parse recipient type
        if (!Enum.TryParse<RecipientType>(request.RecipientType, true, out var recipientType))
            return Error.Validation(_l["email.invalidRecipientType"]);

        // Decrypt encrypted RecipientId from frontend
        Guid? recipientId = null;
        if (!string.IsNullOrEmpty(request.RecipientId))
        {
            recipientId = _idEncryption.TryDecrypt(request.RecipientId);
        }

        // Resolve subject and body
        var subject = request.Subject;
        var body = request.Body;

        // If template is specified, render it
        if (!string.IsNullOrWhiteSpace(request.TemplateKey))
        {
            try
            {
                var rendered = await _templateRenderer.RenderAsync(
                    request.TemplateKey,
                    "en", // Default to English for manual sends
                    request.TemplatePlaceholders ?? new Dictionary<string, object>(),
                    _currentUser.TenantId,
                    ct
                );

                if (!string.IsNullOrEmpty(rendered.Subject))
                    subject = rendered.Subject;
                body = rendered.Body;
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Template rendering failed for key {Key}",
                    request.TemplateKey
                );
                // Fall back to the provided subject/body
            }
        }

        // Sanitize HTML body — strip dangerous tags and inline event handlers
        body = SanitizeHtml(body);

        // Append signature if provided
        if (!string.IsNullOrWhiteSpace(request.SignatureHtml))
        {
            var sanitizedSignature = SanitizeHtml(request.SignatureHtml);
            body +=
                $"<div style='margin-top:24px;border-top:1px solid #e2e8f0;padding-top:16px'>{sanitizedSignature}</div>";
        }

        // Calculate scheduled send time:
        //   - If user specified ScheduledAt, use it directly
        //   - Otherwise, use the configured delay (default 5 min)
        var scheduledAt =
            request.ScheduledAt
            ?? DateTime.UtcNow.AddMinutes(Math.Max(0, _emailSettings.ManualEmailDelayMinutes));

        // Create audit log entry — email is deferred, not sent immediately
        var logEntry = new SentEmailLog
        {
            Id = Guid.NewGuid(),
            To = request.RecipientEmail,
            Subject = subject,
            Body = body,
            Status = EmailDeliveryStatus.Pending,
            ScheduledAt = scheduledAt,
            SentByAdminId = _currentUser.Id.Value,
            TemplateKey = request.TemplateKey,
            RecipientType = recipientType,
            RecipientId = recipientId,
            Cc = request.Cc != null && request.Cc.Count > 0 ? string.Join(",", request.Cc) : null,
            Bcc =
                request.Bcc != null && request.Bcc.Count > 0 ? string.Join(",", request.Bcc) : null,
        };

        await _logRepo.AddAsync(logEntry, ct);

        // Track template usage statistics
        if (!string.IsNullOrWhiteSpace(request.TemplateKey))
        {
            var template = await _templateRepo.GetByKeyAsync(
                request.TemplateKey,
                "en",
                _currentUser.TenantId,
                ct
            );
            if (template != null)
            {
                template.UsageCount += 1;
                template.LastUsedAt = DateTime.UtcNow;
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Manual email queued: Id={Id}, To={To}, Subject={Subject}, ScheduledAt={ScheduledAt}, Attachments={AttachmentCount}, CC={CcCount}, BCC={BccCount}, SentBy={AdminId}",
            logEntry.Id,
            request.RecipientEmail,
            subject,
            scheduledAt,
            request.Attachments?.Count ?? 0,
            request.Cc?.Count ?? 0,
            request.Bcc?.Count ?? 0,
            _currentUser.Id
        );

        return logEntry.Id.ToString();
    }

    /// <summary>
    /// Strips dangerous HTML tags and inline event handlers from email body.
    /// Removes: script, iframe, embed, object, form, style tags + on* event handlers.
    /// </summary>
    private static string SanitizeHtml(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return html;

        // Remove dangerous tags and their content
        var dangerousTags = new[] { "script", "iframe", "embed", "object", "form", "style" };
        foreach (var tag in dangerousTags)
        {
            html = Regex.Replace(
                html,
                $@"<{tag}[^>]*>.*?</{tag}>",
                string.Empty,
                RegexOptions.IgnoreCase | RegexOptions.Singleline
            );
            // Also remove self-closing variants
            html = Regex.Replace(html, $@"<{tag}[^>]*/\s*>", string.Empty, RegexOptions.IgnoreCase);
        }

        // Remove inline event handlers (onclick, onload, onerror, etc.)
        html = Regex.Replace(
            html,
            @"\s+on\w+\s*=\s*([""'][^""']*[""']|\S+)",
            string.Empty,
            RegexOptions.IgnoreCase
        );

        // Remove javascript: protocol in href/src attributes
        html = Regex.Replace(
            html,
            @"(href|src)\s*=\s*([""'])\s*javascript\s*:[^""']*\2",
            "$1=$2#$2",
            RegexOptions.IgnoreCase
        );

        return html;
    }
}
