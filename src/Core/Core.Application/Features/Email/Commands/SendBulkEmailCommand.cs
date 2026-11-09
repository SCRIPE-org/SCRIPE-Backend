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

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Command
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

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
    string? SignatureHtml = null
) : ICommand<List<string>>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Communication.BulkEmails.Enabled";
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Handler
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Represents the SendBulkEmailCommandHandler type.
/// </summary>
public sealed class SendBulkEmailCommandHandler
    : IRequestHandler<SendBulkEmailCommand, Result<List<string>>>
{
    private readonly ITemplateRenderer _templateRenderer;
    private readonly ISentEmailLogRepository _logRepo;
    private readonly IMessageTemplateRepository _templateRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<SendBulkEmailCommandHandler> _logger;
    private readonly ManualEmailSettings _emailSettings;
    private readonly IFeatureChecker _featureChecker;

    public SendBulkEmailCommandHandler(
        ITemplateRenderer templateRenderer,
        ISentEmailLogRepository logRepo,
        IMessageTemplateRepository templateRepo,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<SendBulkEmailCommandHandler> logger,
        IOptions<ManualEmailSettings> emailSettings,
        IFeatureChecker featureChecker
    )
    {
        _templateRenderer = templateRenderer;
        _logRepo = logRepo;
        _templateRepo = templateRepo;
        _unitOfWork = unitOfWork;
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

        // Mirrors SendManualEmailCommand: a platform-level caller with no tenant context has no
        // per-day identity to rate-limit against, and SentEmailLog.TenantId carries no documented
        // global/system-row design. Platform super admins bypass FeatureCheckBehavior and reach
        // this handler with a null tenant, so reject cleanly instead of writing untenanted rows.
        // Must run before any entity construction.
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var recipients = request.RecipientEmails.Distinct().ToList();

        // Quota check: this path enforced no daily cap at all, so a caller could queue 500 rows
        // per request indefinitely. Charged against Communication.ManualEmails.MaxPerDay because
        // no BulkEmails.MaxPerDay definition exists in the feature catalog — GetLimitAsync returns
        // -1 (unlimited) for an unknown name, so gating on a bulk-specific key would silently
        // enforce nothing. Both paths write SentEmailLog rows and share one daily send budget.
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
            // The whole batch is charged up front — testing only the running total would let a
            // single 500-recipient request overshoot any smaller cap in one call.
            if (sentTodayCount + recipients.Count > maxEmailsPerDay)
            {
                return Error.Validation(
                    $"Daily email limit reached ({maxEmailsPerDay}); this bulk send requires {recipients.Count} more."
                );
            }
        }

        // Resolve body (template or freeform)
        var body = request.Body;
        if (!string.IsNullOrWhiteSpace(request.TemplateKey))
        {
            try
            {
                var rendered = await _templateRenderer.RenderAsync(
                    request.TemplateKey,
                    _currentUser.Language ?? "en",
                    request.TemplatePlaceholders ?? new Dictionary<string, object>(),
                    _currentUser.TenantId,
                    cancellationToken
                );
                body = rendered.Body;
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Template rendering failed for bulk send, key={Key}",
                    request.TemplateKey
                );
            }
        }

        // Sanitize HTML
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

        var ccStr =
            request.Cc != null && request.Cc.Count > 0 ? string.Join(",", request.Cc) : null;
        var bccStr =
            request.Bcc != null && request.Bcc.Count > 0 ? string.Join(",", request.Bcc) : null;

        var ids = new List<string>();

        foreach (var recipientEmail in recipients)
        {
            var entry = new SentEmailLog
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                To = recipientEmail,
                Subject = request.Subject,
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
            ids.Add(entry.Id.ToString());
        }

        // Track template usage statistics
        if (!string.IsNullOrWhiteSpace(request.TemplateKey))
        {
            var template = await _templateRepo.GetByKeyAsync(
                request.TemplateKey,
                _currentUser.Language ?? "en",
                _currentUser.TenantId,
                cancellationToken
            );
            if (template != null)
            {
                template.UsageCount += ids.Count;
                template.LastUsedAt = DateTime.UtcNow;
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Bulk email queued: Count={Count}, ScheduledAt={ScheduledAt}, SentBy={AdminId}",
            ids.Count,
            scheduledAt,
            _currentUser.Id
        );

        return ids;
    }
}
