using System.Text.RegularExpressions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Application.Features.Email.Commands;

// ═══════════════════════════════════════════════════════════
// Command
// ═══════════════════════════════════════════════════════════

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
) : ICommand<List<string>>;

// ═══════════════════════════════════════════════════════════
// Handler
// ═══════════════════════════════════════════════════════════

public sealed class SendBulkEmailCommandHandler
    : ICommandHandler<SendBulkEmailCommand, List<string>>
{
    private readonly ITemplateRenderer _templateRenderer;
    private readonly ISentEmailLogRepository _logRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<SendBulkEmailCommandHandler> _logger;
    private readonly ManualEmailSettings _emailSettings;

    public SendBulkEmailCommandHandler(
        ITemplateRenderer templateRenderer,
        ISentEmailLogRepository logRepo,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<SendBulkEmailCommandHandler> logger,
        IOptions<ManualEmailSettings> emailSettings
    )
    {
        _templateRenderer = templateRenderer;
        _logRepo = logRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _logger = logger;
        _emailSettings = emailSettings.Value;
    }

    public async Task<Result<List<string>>> Handle(
        SendBulkEmailCommand request,
        CancellationToken ct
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

        // Resolve body (template or freeform)
        var body = request.Body;
        if (!string.IsNullOrWhiteSpace(request.TemplateKey))
        {
            try
            {
                var rendered = await _templateRenderer.RenderAsync(
                    request.TemplateKey,
                    "en",
                    request.TemplatePlaceholders ?? new Dictionary<string, object>(),
                    _currentUser.TenantId,
                    ct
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
        body = SanitizeHtml(body);

        if (!string.IsNullOrWhiteSpace(request.SignatureHtml))
        {
            var sanitizedSignature = SanitizeHtml(request.SignatureHtml);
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

        foreach (var recipientEmail in request.RecipientEmails.Distinct())
        {
            var entry = new SentEmailLog
            {
                Id = Guid.NewGuid(),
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

            await _logRepo.AddAsync(entry, ct);
            ids.Add(entry.Id.ToString());
        }

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Bulk email queued: Count={Count}, Subject={Subject}, ScheduledAt={ScheduledAt}, SentBy={AdminId}",
            ids.Count,
            request.Subject,
            scheduledAt,
            _currentUser.Id
        );

        return ids;
    }

    private static string SanitizeHtml(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return html;
        var dangerousTags = new[] { "script", "iframe", "embed", "object", "form", "style" };
        foreach (var tag in dangerousTags)
        {
            html = Regex.Replace(
                html,
                $@"<{tag}[^>]*>.*?</{tag}>",
                string.Empty,
                RegexOptions.IgnoreCase | RegexOptions.Singleline
            );
            html = Regex.Replace(html, $@"<{tag}[^>]*/\s*>", string.Empty, RegexOptions.IgnoreCase);
        }
        html = Regex.Replace(
            html,
            @"\s+on\w+\s*=\s*([""'][^""']*[""']|\S+)",
            string.Empty,
            RegexOptions.IgnoreCase
        );
        html = Regex.Replace(
            html,
            @"(href|src)\s*=\s*([""'])\s*javascript\s*:[^""']*\2",
            "$1=$2#$2",
            RegexOptions.IgnoreCase
        );
        return html;
    }
}
