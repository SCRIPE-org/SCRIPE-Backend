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
    Dictionary<string, object>? TemplatePlaceholders
) : ICommand<string>;

// ═══════════════════════════════════════════════════════════
// Handler
// ═══════════════════════════════════════════════════════════

public sealed class SendManualEmailCommandHandler : ICommandHandler<SendManualEmailCommand, string>
{
    private readonly IIdEncryptionService _idEncryption;
    private readonly ITemplateRenderer _templateRenderer;
    private readonly ISentEmailLogRepository _logRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ILogger<SendManualEmailCommandHandler> _logger;
    private readonly ManualEmailSettings _emailSettings;

    public SendManualEmailCommandHandler(
        IIdEncryptionService idEncryption,
        ITemplateRenderer templateRenderer,
        ISentEmailLogRepository logRepo,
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

        // Calculate scheduled send time
        var delayMinutes = Math.Max(0, _emailSettings.ManualEmailDelayMinutes);
        var scheduledAt = DateTime.UtcNow.AddMinutes(delayMinutes);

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
        };

        await _logRepo.AddAsync(logEntry, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Manual email queued: Id={Id}, To={To}, Subject={Subject}, ScheduledAt={ScheduledAt}, SentBy={AdminId}",
            logEntry.Id,
            request.RecipientEmail,
            subject,
            scheduledAt,
            _currentUser.Id
        );

        return logEntry.Id.ToString();
    }
}
