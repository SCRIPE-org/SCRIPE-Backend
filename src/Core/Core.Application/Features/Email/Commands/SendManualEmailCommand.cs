using Core.Application.Abstractions;
using Core.Application.Common;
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
    private readonly IEmailQueue _emailQueue;
    private readonly ITemplateRenderer _templateRenderer;
    private readonly ISentEmailLogRepository _logRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<SendManualEmailCommandHandler> _logger;

    public SendManualEmailCommandHandler(
        IEmailQueue emailQueue,
        ITemplateRenderer templateRenderer,
        ISentEmailLogRepository logRepo,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<SendManualEmailCommandHandler> logger
    )
    {
        _emailQueue = emailQueue;
        _templateRenderer = templateRenderer;
        _logRepo = logRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result<string>> Handle(SendManualEmailCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.RecipientEmail))
            return Error.Validation("Recipient email is required.");

        if (string.IsNullOrWhiteSpace(request.Subject))
            return Error.Validation("Subject is required.");

        if (!_currentUser.IsAuthenticated || _currentUser.Id == null)
            return Error.Forbidden("Must be authenticated to send emails.");

        // Parse recipient type
        if (!Enum.TryParse<RecipientType>(request.RecipientType, true, out var recipientType))
            return Error.Validation(
                "Invalid recipient type. Must be 'Admin', 'User', or 'Custom'."
            );

        Guid? recipientId = null;
        if (
            !string.IsNullOrEmpty(request.RecipientId)
            && Guid.TryParse(request.RecipientId, out var rid)
        )
            recipientId = rid;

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

        // Queue the email for background sending
        var emailMessage = new EmailMessage(
            To: request.RecipientEmail,
            Subject: subject,
            Body: body,
            IsHtml: true
        );

        await _emailQueue.QueueEmailAsync(emailMessage, ct);

        _logger.LogInformation(
            "Manual email queued: To={To}, Subject={Subject}, SentBy={AdminId}",
            request.RecipientEmail,
            subject,
            _currentUser.Id
        );

        return logEntry.Id.ToString();
    }
}
