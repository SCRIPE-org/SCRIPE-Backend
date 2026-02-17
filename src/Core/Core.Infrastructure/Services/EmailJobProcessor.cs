using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Hangfire;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Email job processor for Hangfire.
/// Handles both immediate email sending (fire-and-forget) and
/// deferred email processing (recurring job for the delayed queue).
/// </summary>
public class EmailJobProcessor
{
    private readonly IEmailSender _emailSender;
    private readonly ISentEmailLogRepository _logRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<EmailJobProcessor> _logger;

    public EmailJobProcessor(
        IEmailSender emailSender,
        ISentEmailLogRepository logRepo,
        IUnitOfWork unitOfWork,
        ILogger<EmailJobProcessor> logger
    )
    {
        _emailSender = emailSender;
        _logRepo = logRepo;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    /// <summary>
    /// Send a single email immediately — called by Hangfire (fire-and-forget).
    /// </summary>
    [AutomaticRetry(Attempts = 3, DelaysInSeconds = [10, 60, 300])]
    [JobDisplayName("Send Email: {0}")]
    public async Task SendEmailAsync(string to, string subject, string body)
    {
        await _emailSender.SendEmailAsync(to, subject, body);
    }

    /// <summary>
    /// Send a templated email — called by Hangfire (fire-and-forget).
    /// </summary>
    [AutomaticRetry(Attempts = 3, DelaysInSeconds = [10, 60, 300])]
    [JobDisplayName("Send Templated Email: {0}")]
    public async Task SendTemplatedEmailAsync(
        string to,
        string templateName,
        Dictionary<string, string> placeholders
    )
    {
        await _emailSender.SendTemplatedEmailAsync(to, templateName, placeholders);
    }

    /// <summary>
    /// Process pending deferred emails whose ScheduledAt time has passed.
    /// Called by Hangfire as a recurring job (every 30 seconds).
    /// Visible in Hangfire Dashboard under "Recurring Jobs".
    /// </summary>
    [AutomaticRetry(Attempts = 1)]
    [JobDisplayName("Process Pending Deferred Emails")]
    public async Task ProcessPendingEmailsAsync()
    {
        const int batchSize = 50;
        var dueEmails = await _logRepo.GetPendingEmailsDueAsync(DateTime.UtcNow, batchSize);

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

                await _emailSender.SendEmailAsync(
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
                    attachments
                );

                email.Status = EmailDeliveryStatus.Sent;
                email.SentAt = DateTime.UtcNow;

                _logger.LogInformation(
                    "Email sent: Id={Id}, To={To}, Subject={Subject}",
                    email.Id,
                    email.To,
                    email.Subject
                );
            }
            catch (Exception ex)
            {
                email.Status = EmailDeliveryStatus.Failed;
                email.ErrorMessage = ex.Message;

                _logger.LogError(ex, "Failed to send email: Id={Id}, To={To}", email.Id, email.To);
            }

            await _logRepo.UpdateAsync(email);
        }

        await _unitOfWork.SaveChangesAsync();
    }

    /// <summary>
    /// Load attachment files from disk given comma-separated URLs.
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
            try
            {
                var relativePath = url.TrimStart('/');
                if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
                {
                    relativePath = uri.AbsolutePath.TrimStart('/');
                }

                // Strip the "files/" URL prefix since it maps to FileHost/ on disk
                if (relativePath.StartsWith("files/", StringComparison.OrdinalIgnoreCase))
                {
                    relativePath = relativePath.Substring("files/".Length);
                }

                string? filePath = null;
                var possibleBases = new[]
                {
                    Path.Combine(AppContext.BaseDirectory, "FileHost"),
                    Path.Combine(Directory.GetCurrentDirectory(), "FileHost"),
                };

                foreach (var basePath in possibleBases)
                {
                    var candidate = Path.Combine(
                        basePath,
                        relativePath.Replace('/', Path.DirectorySeparatorChar)
                    );
                    if (File.Exists(candidate))
                    {
                        filePath = candidate;
                        break;
                    }
                }

                if (filePath == null)
                {
                    _logger.LogWarning("Attachment file not found: {Url}", url);
                    continue;
                }

                var fileName = Path.GetFileName(filePath);
                var content = await File.ReadAllBytesAsync(filePath);
                var ext = Path.GetExtension(fileName).ToLowerInvariant();
                var contentType = ext switch
                {
                    ".pdf" => "application/pdf",
                    ".doc" => "application/msword",
                    ".docx" =>
                        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    ".xls" => "application/vnd.ms-excel",
                    ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    ".png" => "image/png",
                    ".jpg" or ".jpeg" => "image/jpeg",
                    ".gif" => "image/gif",
                    ".zip" => "application/zip",
                    ".txt" => "text/plain",
                    ".csv" => "text/csv",
                    _ => "application/octet-stream",
                };

                result.Add(new EmailAttachment(fileName, content, contentType));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load attachment: {Url}", url);
            }
        }

        return result;
    }
}
