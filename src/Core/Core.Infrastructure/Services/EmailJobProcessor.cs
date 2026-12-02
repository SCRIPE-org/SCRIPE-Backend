using System.Diagnostics;
using Core.Application.Abstractions;
using Core.Application.Emails;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Hangfire;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Email job processor for immediate and deferred email sending.
/// Immediate sends are queued by Hangfire on the dedicated <c>emails</c> queue.
/// Deferred sends are driven by <c>EmailProcessingJob</c> and flushed per message.
/// </summary>
public class EmailJobProcessor
{
    private readonly IEmailSender _emailSender;
    private readonly ISentEmailLogRepository _logRepo;
    private readonly IFileService _fileService;
    private readonly ILogger<EmailJobProcessor> _logger;
    private readonly IHostEnvironment? _hostEnvironment;

    public EmailJobProcessor(
        IEmailSender emailSender,
        ISentEmailLogRepository logRepo,
        IFileService fileService,
        ILogger<EmailJobProcessor> logger,
        IHostEnvironment? hostEnvironment = null
    )
    {
        _emailSender = emailSender;
        _logRepo = logRepo;
        _fileService = fileService;
        _logger = logger;
        _hostEnvironment = hostEnvironment;
    }

    /// <summary>
    /// Send a single email immediately — called by Hangfire on the <c>emails</c> queue.
    /// </summary>
    [Queue("emails")]
    [AutomaticRetry(
        Attempts = 3,
        DelaysInSeconds = [10, 60, 300],
        ExceptOn = [typeof(PermanentEmailDeliveryException)]
    )]
    [JobDisplayName("Send Email")]
    public Task SendEmailAsync(
        string to,
        string subject,
        string body,
        EmailSenderRole role = EmailSenderRole.Default
    ) =>
        ExecuteImmediateSendAsync(
            () => _emailSender.ForRole(role).SendEmailAsync(to, subject, body),
            to,
            role,
            $"subject:{subject}"
        );

    /// <summary>
    /// Send a templated email — called by Hangfire on the <c>emails</c> queue.
    /// </summary>
    [Queue("emails")]
    [AutomaticRetry(
        Attempts = 3,
        DelaysInSeconds = [10, 60, 300],
        ExceptOn = [typeof(PermanentEmailDeliveryException)]
    )]
    [JobDisplayName("Send Templated Email")]
    public Task SendTemplatedEmailAsync(
        string to,
        string templateName,
        Dictionary<string, string> placeholders,
        EmailSenderRole role = EmailSenderRole.Default
    ) =>
        ExecuteImmediateSendAsync(
            () =>
                _emailSender.ForRole(role).SendTemplatedEmailAsync(to, templateName, placeholders),
            to,
            role,
            $"template:{templateName}"
        );

    private async Task ExecuteImmediateSendAsync(
        Func<Task> sendAction,
        string recipient,
        EmailSenderRole role,
        string contextLabel
    )
    {
        var maskedRecipient = LogPiiMasker.MaskEmail(recipient);
        var safeContext = EmailHeaderSanitizer.Sanitize(contextLabel);

        try
        {
            await sendAction();
        }
        catch (PermanentEmailDeliveryException ex)
        {
            RecordFailureTelemetry(ex, role);

            if (_hostEnvironment?.IsDevelopment() == true)
            {
                _logger.LogWarning(
                    ex,
                    "[DEV EMAIL JOB FALLBACK] Suppressing permanent email provider failure ({StatusCode}) for {Recipient} (Role: {Role}, Context: {Context}) in Development.",
                    ex.StatusCode,
                    maskedRecipient,
                    role,
                    safeContext
                );
                return;
            }

            _logger.LogError(
                ex,
                "Permanent email delivery failure via {Provider} ({StatusCode}) for {Recipient} (Role: {Role}, Context: {Context}); Hangfire retry skipped.",
                ex.Provider,
                ex.StatusCode,
                maskedRecipient,
                role,
                safeContext
            );
            throw;
        }
        catch (Exception ex)
        {
            RecordFailureTelemetry(ex, role);

            if (_hostEnvironment?.IsDevelopment() == true)
            {
                _logger.LogWarning(
                    ex,
                    "[DEV EMAIL JOB FALLBACK] Suppressing email job exception for {Recipient} (Role: {Role}, Context: {Context}) in Development so background worker does not crash.",
                    maskedRecipient,
                    role,
                    safeContext
                );
                return;
            }

            _logger.LogError(
                ex,
                "Email job dispatch failed for {Recipient} (Role: {Role}, Context: {Context}); Hangfire will retry if attempts remain.",
                maskedRecipient,
                role,
                safeContext
            );
            throw;
        }
    }

    internal static void RecordFailureTelemetry(Exception ex, EmailSenderRole role)
    {
        var activity = Activity.Current;
        if (activity is null)
            return;

        activity.SetTag("email.job.failed", true);
        activity.SetTag("email.role", role.ToString());
        activity.SetTag("email.exception_type", ex.GetType().Name);
        if (ex is EmailDeliveryException emailEx)
        {
            activity.SetTag("email.provider", emailEx.Provider);
            activity.SetTag("email.transient", emailEx.IsTransient);
            activity.SetTag("email.configuration_error", emailEx.IsConfigurationError);
            if (emailEx.StatusCode.HasValue)
            {
                activity.SetTag("email.http_status_code", (int)emailEx.StatusCode.Value);
            }
        }
    }

    /// <summary>
    /// Process pending deferred emails whose ScheduledAt time has passed, flushing each
    /// delivery outcome immediately to <c>CommunicationDbContext</c> so mid-batch crashes
    /// never duplicate already-dispatched messages.
    /// </summary>
    [Queue("emails")]
    [AutomaticRetry(Attempts = 1)]
    [JobDisplayName("Process Pending Deferred Emails")]
    public async Task ProcessPendingEmailsAsync(CancellationToken ct = default)
    {
        const int batchSize = 50;
        var dueEmails = await _logRepo.GetPendingEmailsDueAsync(DateTime.UtcNow, batchSize, ct);

        if (dueEmails.Count == 0)
            return;

        _logger.LogInformation("Processing {Count} due email(s)", dueEmails.Count);

        foreach (var email in dueEmails)
        {
            try
            {
                List<EmailAttachment>? attachments = null;
                if (!string.IsNullOrWhiteSpace(email.Attachments))
                {
                    attachments = await LoadAttachmentsAsync(email.Attachments, ct);
                }

                await _emailSender
                    .ForRole(email.SenderRole)
                    .SendEmailAsync(
                        email.To,
                        email.Subject,
                        email.Body,
                        email.Cc?.Split(
                            ',',
                            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                        ),
                        email.Bcc?.Split(
                            ',',
                            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                        ),
                        attachments,
                        ct
                    );

                email.Status = EmailDeliveryStatus.Sent;
                email.SentAt = DateTime.UtcNow;

                _logger.LogInformation("Email sent: Id={Id}", email.Id);
            }
            catch (Exception ex)
            {
                RecordFailureTelemetry(ex, email.SenderRole);
                email.Status = EmailDeliveryStatus.Failed;
                email.ErrorMessage = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;

                _logger.LogError(ex, "Failed to send email: Id={Id}", email.Id);
            }

            await _logRepo.UpdateAsync(email, ct);
            await _logRepo.SaveChangesAsync(ct);
        }
    }

    private async Task<List<EmailAttachment>> LoadAttachmentsAsync(
        string attachmentsCsv,
        CancellationToken ct
    )
    {
        var result = new List<EmailAttachment>();
        var urls = attachmentsCsv
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Take(EmailAttachmentPathPolicy.MaxAttachmentsPerEmail);

        foreach (var rawUrl in urls)
        {
            if (
                !EmailAttachmentPathPolicy.TryNormalizeAttachmentUrl(
                    rawUrl,
                    out var normalizedUrl,
                    out _
                )
            )
            {
                _logger.LogWarning("Rejected unsafe email attachment path: {Url}", rawUrl);
                continue;
            }

            var file = await _fileService.LoadFileAsync(normalizedUrl, ct);
            if (file != null && file.Content.Length <= EmailAttachmentPathPolicy.MaxAttachmentBytes)
            {
                result.Add(
                    new EmailAttachment(
                        EmailSecurityPolicies.SanitizeAttachmentFileName(file.FileName),
                        file.Content,
                        EmailSecurityPolicies.SanitizeContentType(file.ContentType)
                    )
                );
            }
            else
            {
                _logger.LogWarning(
                    "Attachment file not found or exceeded limit: {Url}",
                    normalizedUrl
                );
            }
        }

        return result;
    }
}
