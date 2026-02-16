using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Core.Application.Features.Email.Commands;

// ═══════════════════════════════════════════════════════════
// Command
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Send a manual email from the admin panel.
/// Supports: picking an admin/user recipient, using a template or freeform, and logging.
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
    private readonly IEmailSender _emailSender;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ITemplateRenderer _templateRenderer;
    private readonly ISentEmailLogRepository _logRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ILogger<SendManualEmailCommandHandler> _logger;

    public SendManualEmailCommandHandler(
        IEmailSender emailSender,
        IIdEncryptionService idEncryption,
        ITemplateRenderer templateRenderer,
        ISentEmailLogRepository logRepo,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ILogger<SendManualEmailCommandHandler> logger
    )
    {
        _emailSender = emailSender;
        _idEncryption = idEncryption;
        _templateRenderer = templateRenderer;
        _logRepo = logRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _logger = logger;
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

        // Create audit log entry
        var logEntry = new SentEmailLog
        {
            Id = Guid.NewGuid(),
            To = request.RecipientEmail,
            Subject = subject,
            Body = body,
            Status = EmailDeliveryStatus.Pending,
            SentByAdminId = _currentUser.Id.Value,
            TemplateKey = request.TemplateKey,
            RecipientType = recipientType,
            RecipientId = recipientId,
        };

        await _logRepo.AddAsync(logEntry, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        // Send directly — no queue for manual emails
        try
        {
            await _emailSender.SendEmailAsync(request.RecipientEmail, subject, body, ct);

            logEntry.Status = EmailDeliveryStatus.Sent;
            logEntry.SentAt = DateTime.UtcNow;

            _logger.LogInformation(
                "Manual email sent: To={To}, Subject={Subject}, SentBy={AdminId}",
                request.RecipientEmail,
                subject,
                _currentUser.Id
            );
        }
        catch (Exception ex)
        {
            logEntry.Status = EmailDeliveryStatus.Failed;
            logEntry.ErrorMessage = ex.Message;

            _logger.LogError(
                ex,
                "Failed to send email: To={To}, Subject={Subject}",
                request.RecipientEmail,
                subject
            );
        }

        await _logRepo.UpdateAsync(logEntry, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return logEntry.Id.ToString();
    }
}
