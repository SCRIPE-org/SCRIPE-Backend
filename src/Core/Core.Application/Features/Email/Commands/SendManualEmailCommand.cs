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
/// Settings for manual email delay. Bound from appsettings "Email" section.
/// </summary>
public sealed class ManualEmailSettings
{
    public const string SectionName = "Email";

    /// <summary>
    /// Number of minutes to delay manual email sends (default 5). Set to 0 to send immediately.
    /// </summary>
    public int ManualEmailDelayMinutes { get; set; } = 5;
}

/// <summary>
/// Send a manual email from the admin panel (deferred by a configurable delay for cancellation).
/// </summary>
public sealed record SendManualEmailCommand(
    string RecipientType,
    string? RecipientId,
    string RecipientEmail,
    string? TemplateKey,
    string Subject,
    string Body,
    Dictionary<string, object>? TemplatePlaceholders,
    DateTime? ScheduledAt = null,
    List<string>? Attachments = null,
    string? SignatureHtml = null,
    List<string>? Cc = null,
    List<string>? Bcc = null,
    string? TemplateLanguage = null
) : ICommand<string>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Communication.ManualEmails.Enabled";
}

/// <summary>
/// Shared wire names for manual email. Numeric database values are not API names.
/// </summary>
internal static class ManualEmailRecipientTypes
{
    private static readonly Dictionary<string, RecipientType> Names =
        Enum.GetValues<RecipientType>()
            .ToDictionary(type => type.ToString(), StringComparer.OrdinalIgnoreCase);

    public static bool TryParse(string? value, out RecipientType type) =>
        Names.TryGetValue(value?.Trim() ?? string.Empty, out type);
}

/// <summary>
/// Persists a manual email log entry on <c>CommunicationDbContext</c> and returns its encrypted ID.
/// </summary>
public sealed class SendManualEmailCommandHandler
    : IRequestHandler<SendManualEmailCommand, Result<string>>
{
    private readonly IIdEncryptionService _idEncryption;
    private readonly ITemplateRenderer _templateRenderer;
    private readonly ISentEmailLogRepository _logRepo;
    private readonly IMessageTemplateRepository _templateRepo;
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

        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");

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

        if (!ManualEmailRecipientTypes.TryParse(request.RecipientType, out var recipientType))
            return Error.Validation(_l["email.invalidRecipientType"]);

        List<string>? normalizedAttachments = null;
        if (request.Attachments is { Count: > 0 })
        {
            if (request.Attachments.Count > EmailAttachmentPathPolicy.MaxAttachmentsPerEmail)
            {
                return Error.Validation(
                    $"Maximum {EmailAttachmentPathPolicy.MaxAttachmentsPerEmail} attachments allowed per email."
                );
            }

            normalizedAttachments = new List<string>(request.Attachments.Count);
            foreach (var rawAttachment in request.Attachments)
            {
                if (
                    !EmailAttachmentPathPolicy.TryNormalizeAttachmentUrl(
                        rawAttachment,
                        out var normalized,
                        out _
                    )
                )
                {
                    return Error.Validation("Invalid email attachment path.");
                }
                normalizedAttachments.Add(normalized);
            }
        }

        Guid? recipientId = null;
        if (!string.IsNullOrWhiteSpace(request.RecipientId))
        {
            var decryptedRecipientId = _idEncryption.TryDecrypt(request.RecipientId.Trim());
            if (!decryptedRecipientId.HasValue || decryptedRecipientId.Value == Guid.Empty)
            {
                return Error.Validation(ErrorCodes.InvalidId, "Invalid recipient identifier.");
            }
            recipientId = decryptedRecipientId.Value;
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
                    "Template rendering failed for key {Key}",
                    request.TemplateKey
                );
                return Error.Validation(ex.Message);
            }
        }

        // Preserve trusted platform-seeded ScripeEmailTheme dark-mode/mobile stylesheets;
        // sanitize all freeform and tenant-authored template bodies.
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

        var logEntry = new SentEmailLog
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            To = EmailHeaderSanitizer.SanitizeAddress(request.RecipientEmail),
            Subject = EmailHeaderSanitizer.Sanitize(subject),
            Body = body,
            Status = EmailDeliveryStatus.Pending,
            ScheduledAt = scheduledAt,
            SentByAdminId = _currentUser.Id.Value,
            TemplateKey = request.TemplateKey,
            RecipientType = recipientType,
            RecipientId = recipientId,
            Cc = request.Cc is { Count: > 0 } ? string.Join(",", request.Cc) : null,
            Bcc = request.Bcc is { Count: > 0 } ? string.Join(",", request.Bcc) : null,
            Attachments = normalizedAttachments is { Count: > 0 }
                ? string.Join(",", normalizedAttachments)
                : null,
        };

        await _logRepo.AddAsync(logEntry, cancellationToken);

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
                template.UsageCount += 1;
                template.LastUsedAt = DateTime.UtcNow;
            }
        }

        // Flush CommunicationDbContext via _logRepo (shared with _templateRepo), never Identity's IUnitOfWork.
        await _logRepo.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Manual email queued: Id={Id}, ScheduledAt={ScheduledAt}, Attachments={AttachmentCount}, CC={CcCount}, BCC={BccCount}, SentBy={AdminId}",
            logEntry.Id,
            scheduledAt,
            normalizedAttachments?.Count ?? 0,
            request.Cc?.Count ?? 0,
            request.Bcc?.Count ?? 0,
            _currentUser.Id
        );

        return _idEncryption.Encrypt(logEntry.Id);
    }
}
