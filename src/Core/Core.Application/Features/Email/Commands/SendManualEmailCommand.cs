using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Features.Html;
using Core.Application.Idempotency;
using Core.Application.Localization;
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

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Command
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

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
    List<string>? Bcc = null,
    /// <summary>
    /// Optional: language of the selected template (e.g. "ar", "en").
    /// If set, the backend fetches this language version of the template.
    /// Falls back to the current user's language if not provided.
    /// </summary>
    string? TemplateLanguage = null
) : ICommand<string>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Communication.ManualEmails.Enabled";
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Handler
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Represents the SendManualEmailCommandHandler type.
/// </summary>
public sealed class SendManualEmailCommandHandler
    : IRequestHandler<SendManualEmailCommand, Result<string>>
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
    private readonly IFeatureChecker _featureChecker;

    public SendManualEmailCommandHandler(
        IIdEncryptionService idEncryption,
        ITemplateRenderer templateRenderer,
        ISentEmailLogRepository logRepo,
        IMessageTemplateRepository templateRepo,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ILogger<SendManualEmailCommandHandler> logger,
        IOptions<ManualEmailSettings> emailSettings,
        IFeatureChecker featureChecker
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
        _featureChecker = featureChecker;
    }

    public async Task<Result<string>> Handle(
        SendManualEmailCommand request,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(request.RecipientEmail))
            return Error.Validation(_l.Required("recipientEmail"));

        if (string.IsNullOrWhiteSpace(request.Subject))
            return Error.Validation(_l.Required("subject"));

        if (!_currentUser.IsAuthenticated || _currentUser.Id == null)
            return Error.Forbidden(_l["email.mustBeAuthenticated"]);

        // A platform-level caller with no tenant context (e.g. an unimpersonated Super Admin) has
        // no per-day identity to rate-limit against, and SentEmailLog.TenantId carries no
        // documented global/system-row design (just "Tenant scoping ID") the way e.g.
        // CustomField.TenantId does -- so reject cleanly up front instead of silently coalescing
        // to Guid.Empty for the quota check below. That coalesce previously made every no-tenant
        // caller platform-wide share one fake Guid.Empty quota bucket checked against the default
        // limit of 0, so it unconditionally rejected (0 >= 0 is always true) instead of signaling
        // why. Must run before any entity construction.
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        // Quota check: daily manual email limit (Communication.ManualEmails.MaxPerDay). This was
        // previously only enforced by the dead Communication.Application.Commands.Send vertical,
        // never on this live send path — any tenant could send unlimited manual emails regardless
        // of their edition's configured cap.
        var maxEmailsPerDay = await _featureChecker.GetLimitAsync(
            tenantId.Value,
            "Communication.ManualEmails.MaxPerDay",
            cancellationToken
        );
        if (maxEmailsPerDay >= 0)
        {
            var startOfDay = DateTime.UtcNow.Date;
            var sentTodayCount = await _logRepo.CountAsync(
                x => x.TenantId == tenantId.Value && x.CreatedAt >= startOfDay && !x.IsDeleted,
                cancellationToken
            );
            if (sentTodayCount >= maxEmailsPerDay)
            {
                return Error.Validation(
                    $"Maximum manual emails limit reached for today ({maxEmailsPerDay})."
                );
            }
        }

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
                    request.TemplateLanguage ?? _currentUser.Language ?? "en",
                    request.TemplatePlaceholders ?? new Dictionary<string, object>(),
                    _currentUser.TenantId,
                    cancellationToken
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
        body = HtmlAllowlistSanitizer.SanitizeEmail(body);

        // Append signature if provided
        if (!string.IsNullOrWhiteSpace(request.SignatureHtml))
        {
            var sanitizedSignature = HtmlAllowlistSanitizer.SanitizeEmail(request.SignatureHtml);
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
            TenantId = _currentUser.TenantId,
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
            Attachments =
                request.Attachments != null && request.Attachments.Count > 0
                    ? string.Join(",", request.Attachments)
                    : null,
        };

        await _logRepo.AddAsync(logEntry, cancellationToken);

        // Track template usage statistics
        if (!string.IsNullOrWhiteSpace(request.TemplateKey))
        {
            var template = await _templateRepo.GetByKeyAsync(
                request.TemplateKey,
                request.TemplateLanguage ?? _currentUser.Language ?? "en",
                _currentUser.TenantId,
                cancellationToken
            );
            if (template != null)
            {
                template.UsageCount += 1;
                template.LastUsedAt = DateTime.UtcNow;
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Manual email queued: Id={Id}, ScheduledAt={ScheduledAt}, Attachments={AttachmentCount}, CC={CcCount}, BCC={BccCount}, SentBy={AdminId}",
            logEntry.Id,
            scheduledAt,
            request.Attachments?.Count ?? 0,
            request.Cc?.Count ?? 0,
            request.Bcc?.Count ?? 0,
            _currentUser.Id
        );

        return logEntry.Id.ToString();
    }
}
