using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Hangfire;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Email job processor for immediate and deferred email sending.
/// Immediate sends are queued by Hangfire when that provider is enabled.
/// Deferred sends are driven by EmailProcessingJob through the configured
/// recurring background-job provider.
/// </summary>
public class EmailJobProcessor
{
    private readonly IEmailSender _emailSender;
    private readonly ISentEmailLogRepository _logRepo;
    private readonly IFileService _fileService;
    private readonly ILogger<EmailJobProcessor> _logger;

    // No IUnitOfWork here by design: the ambient one is bound to Identity's DbContext, and
    // SentEmailLog belongs to Communication's. Delivery-status writes save through _logRepo.
    public EmailJobProcessor(
        IEmailSender emailSender,
        ISentEmailLogRepository logRepo,
        IFileService fileService,
        ILogger<EmailJobProcessor> logger
    )
    {
        _emailSender = emailSender;
        _logRepo = logRepo;
        _fileService = fileService;
        _logger = logger;
    }

    /// <summary>
    /// Send a single email immediately — called by Hangfire (fire-and-forget).
    /// </summary>
    [AutomaticRetry(Attempts = 3, DelaysInSeconds = [10, 60, 300])]
    [JobDisplayName("Send Email: {0}")]
    public async Task SendEmailAsync(
        string to,
        string subject,
        string body,
        EmailSenderRole role = EmailSenderRole.Default
    )
    {
        await _emailSender.ForRole(role).SendEmailAsync(to, subject, body);
    }

    /// <summary>
    /// Send a templated email — called by Hangfire (fire-and-forget).
    /// </summary>
    [AutomaticRetry(Attempts = 3, DelaysInSeconds = [10, 60, 300])]
    [JobDisplayName("Send Templated Email: {0}")]
    public async Task SendTemplatedEmailAsync(
        string to,
        string templateName,
        Dictionary<string, string> placeholders,
        EmailSenderRole role = EmailSenderRole.Default
    )
    {
        await _emailSender.ForRole(role).SendTemplatedEmailAsync(to, templateName, placeholders);
    }

    /// <summary>
    /// Process pending deferred emails whose ScheduledAt time has passed.
    /// Called by EmailProcessingJob so it works with Native, Hangfire, and Quartz.
    /// </summary>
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
                // Load attachments from disk if any
                List<EmailAttachment>? attachments = null;
                if (!string.IsNullOrWhiteSpace(email.Attachments))
                {
                    attachments = await LoadAttachmentsAsync(email.Attachments);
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
                email.Status = EmailDeliveryStatus.Failed;
                email.ErrorMessage = ex.Message;

                _logger.LogError(ex, "Failed to send email: Id={Id}", email.Id);
            }

            await _logRepo.UpdateAsync(email, ct);
        }

        // Must be the log repository's own save: SentEmailLog lives on the Communication
        // DbContext, while the injected IUnitOfWork is bound to Identity's. Flushing the
        // wrong context leaves every row Pending and the recurring job resends it forever.
        await _logRepo.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Load attachment files from disk given comma-separated URLs.
    /// Delegates path resolution and file reading to IFileService.
    /// </summary>
    private async Task<List<EmailAttachment>> LoadAttachmentsAsync(string attachmentsCsv)
    {
        var result = new List<EmailAttachment>();
        var urls = attachmentsCsv.Split(
            ',',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );

        foreach (var url in urls)
        {
            var file = await _fileService.LoadFileAsync(url);
            if (file != null)
            {
                result.Add(new EmailAttachment(file.FileName, file.Content, file.ContentType));
            }
            else
            {
                _logger.LogWarning("Attachment file not found: {Url}", url);
            }
        }

        return result;
    }
}
