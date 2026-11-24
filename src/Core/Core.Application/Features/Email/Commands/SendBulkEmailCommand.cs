using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Features.Html;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Application.Features.Email.Commands;

/// <summary>
/// Send bulk emails to multiple recipients with a shared subject/body.
/// Creates individual SentEmailLog entries for each recipient in a single transaction.
/// </summary>
public sealed record SendBulkEmailCommand(
    List<string> RecipientEmails,
    string Subject,
    string Body,
    string? TemplateKey = null,
    Dictionary<string, object>? TemplatePlaceholders = null,
    DateTime? ScheduledAt = null,
    List<string>? Cc = null,
    List<string>? Bcc = null,
    string? SignatureHtml = null,
    string? TemplateLanguage = null
) : ICommand<List<string>>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Communication.BulkEmails.Enabled";
}

/// <summary>
/// Persists bulk email log entries on <c>CommunicationDbContext</c> and returns encrypted IDs.
/// </summary>
public sealed class SendBulkEmailCommandHandler
    : IRequestHandler<SendBulkEmailCommand, Result<List<string>>>
{
    private readonly IIdEncryptionService _idEncryption;
    private readonly ITemplateRenderer _templateRenderer;
    private readonly ISentEmailLogRepository _logRepo;
    private readonly IMessageTemplateRepository _templateRepo;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<SendBulkEmailCommandHandler> _logger;
    private readonly ManualEmailSettings _emailSettings;
    private readonly IFeatureChecker _featureChecker;

    public SendBulkEmailCommandHandler(
        IIdEncryptionService idEncryption,
        ITemplateRenderer templateRenderer,
        ISentEmailLogRepository logRepo,
        IMessageTemplateRepository templateRepo,
        ICurrentUser currentUser,
        ILogger<SendBulkEmailCommandHandler> logger,
        IOptions<ManualEmailSettings> emailSettings,
        IFeatureChecker featureChecker
    )
    {
        _idEncryption = idEncryption;
        _templateRenderer = templateRenderer;
        _logRepo = logRepo;
        _templateRepo = templateRepo;
        _currentUser = currentUser;
        _logger = logger;
        _emailSettings = emailSettings.Value;
        _featureChecker = featureChecker;
    }

    public async Task<Result<List<string>>> Handle(
        SendBulkEmailCommand request,
        CancellationToken cancellationToken
    )
    {
        if (request.RecipientEmails == null || request.RecipientEmails.Count == 0)
            return Error.Validation("At least one recipient email is required.");

        if (request.RecipientEmails.Count > 500)
            return Error.Validation("Maximum 500 recipients per bulk send.");

        if (string.IsNullOrWhiteSpace(request.Subject))
            return Error.Validation("Subject is required.");

        if (!_currentUser.IsAuthenticated || _currentUser.Id == null)
            return Error.Forbidden("Must be authenticated to send emails.");

        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");

        var recipients = request
            .RecipientEmails.Select(EmailHeaderSanitizer.SanitizeAddress)
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (recipients.Count == 0)
            return Error.Validation("At least one valid recipient email is required.");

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
            if (sentTodayCount + recipients.Count > maxEmailsPerDay)
            {
                return Error.Validation(
                    $"Daily email limit reached ({maxEmailsPerDay}); this bulk send requires {recipients.Count} more."
                );
            }
        }

        var subject = request.Subject;
        var body = request.Body;
        var isPlatformTemplate = false;
        var templateLanguage = request.TemplateLanguage ?? _currentUser.Language ?? "en";

        if (!string.IsNullOrWhiteSpace(request.TemplateKey))
        {
            try
            {
                var rendered = await _templateRenderer.RenderAsync(
                    request.TemplateKey,
                    templateLanguage,
                    request.TemplatePlaceholders ?? new Dictionary<string, object>(),
                    tenantId,
                    cancellationToken
                );
                if (!string.IsNullOrEmpty(rendered.Subject))
                    subject = rendered.Subject;
                body = rendered.Body;
                isPlatformTemplate = rendered.IsPlatformTemplate;
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Template rendering failed for bulk send, key={Key}",
                    request.TemplateKey
                );
                return Error.Validation(ex.Message);
            }
        }

        if (!isPlatformTemplate)
            body = HtmlAllowlistSanitizer.SanitizeEmail(body);

        if (!string.IsNullOrWhiteSpace(request.SignatureHtml))
        {
            var sanitizedSignature = HtmlAllowlistSanitizer.SanitizeEmail(request.SignatureHtml);
            body +=
                $"<div style='margin-top:24px;border-top:1px solid #e2e8f0;padding-top:16px'>{sanitizedSignature}</div>";
        }

        var scheduledAt =
            request.ScheduledAt
            ?? DateTime.UtcNow.AddMinutes(Math.Max(0, _emailSettings.ManualEmailDelayMinutes));

        var safeSubject = EmailHeaderSanitizer.Sanitize(subject);
        var ccStr = request.Cc is { Count: > 0 } ? string.Join(",", request.Cc) : null;
        var bccStr = request.Bcc is { Count: > 0 } ? string.Join(",", request.Bcc) : null;

        var ids = new List<string>(recipients.Count);

        foreach (var recipientEmail in recipients)
        {
            var entry = new SentEmailLog
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                To = recipientEmail,
                Subject = safeSubject,
                Body = body,
                Status = EmailDeliveryStatus.Pending,
                ScheduledAt = scheduledAt,
                SentByAdminId = _currentUser.Id.Value,
                TemplateKey = request.TemplateKey,
                RecipientType = RecipientType.Custom,
                Cc = ccStr,
                Bcc = bccStr,
            };

            await _logRepo.AddAsync(entry, cancellationToken);
            ids.Add(_idEncryption.Encrypt(entry.Id));
        }

        if (!string.IsNullOrWhiteSpace(request.TemplateKey))
        {
            var template = await _templateRepo.GetByKeyAsync(
                request.TemplateKey,
                templateLanguage,
                tenantId,
                cancellationToken
            );
            if (template != null)
            {
                template.UsageCount += ids.Count;
                template.LastUsedAt = DateTime.UtcNow;
            }
        }

        // Flush CommunicationDbContext via _logRepo (shared with _templateRepo), never Identity's IUnitOfWork.
        await _logRepo.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Bulk email queued: Count={Count}, ScheduledAt={ScheduledAt}, SentBy={AdminId}",
            ids.Count,
            scheduledAt,
            _currentUser.Id
        );

        return ids;
    }
}
