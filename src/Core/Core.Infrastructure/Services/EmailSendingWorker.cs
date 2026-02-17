using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Background worker that polls the database for pending emails whose ScheduledAt
/// time has passed, and sends them via IEmailSender.
///
/// Manual emails are deferred by a configurable delay (default 5 min) to give
/// admins a window to cancel. This worker picks them up once they're due.
/// </summary>
public sealed class EmailSendingWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<EmailSendingWorker> _logger;

    /// <summary>
    /// How often the worker polls the database for due emails.
    /// </summary>
    private static readonly TimeSpan PollingInterval = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Maximum emails to process per polling cycle.
    /// </summary>
    private const int BatchSize = 50;

    public EmailSendingWorker(IServiceProvider serviceProvider, ILogger<EmailSendingWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "EmailSendingWorker started — polling every {Interval}s",
            PollingInterval.TotalSeconds
        );

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessPendingEmailsAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in EmailSendingWorker polling cycle");
            }

            await Task.Delay(PollingInterval, stoppingToken);
        }

        _logger.LogInformation("EmailSendingWorker stopped");
    }

    private async Task ProcessPendingEmailsAsync(CancellationToken ct)
    {
        using var scope = _serviceProvider.CreateScope();
        var logRepo = scope.ServiceProvider.GetRequiredService<ISentEmailLogRepository>();
        var emailSender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var dueEmails = await logRepo.GetPendingEmailsDueAsync(DateTime.UtcNow, BatchSize, ct);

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

                await emailSender.SendEmailAsync(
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

                _logger.LogInformation(
                    "Email sent: Id={Id}, To={To}, Subject={Subject}",
                    email.Id,
                    email.To,
                    email.Subject
                );
            }
            catch (Exception ex)
            {
                // Auto-retry with exponential backoff for transient failures
                const int maxAutoRetries = 3;
                if (email.RetryCount < maxAutoRetries)
                {
                    email.RetryCount += 1;
                    // Exponential backoff: 30s, 2min, 8min
                    var backoffSeconds = Math.Pow(4, email.RetryCount) * 7.5;
                    email.ScheduledAt = DateTime.UtcNow.AddSeconds(backoffSeconds);
                    email.Status = EmailDeliveryStatus.Pending; // Keep as pending for retry
                    email.ErrorMessage = $"Retry {email.RetryCount}/{maxAutoRetries}: {ex.Message}";

                    _logger.LogWarning(
                        ex,
                        "Transient failure sending email: Id={Id}, To={To}, Retry={Retry}/{Max}, NextAttempt={NextAttempt}",
                        email.Id,
                        email.To,
                        email.RetryCount,
                        maxAutoRetries,
                        email.ScheduledAt
                    );
                }
                else
                {
                    email.Status = EmailDeliveryStatus.Failed;
                    email.ErrorMessage =
                        $"Permanently failed after {maxAutoRetries} retries: {ex.Message}";

                    _logger.LogError(
                        ex,
                        "Permanently failed to send email after {Max} retries: Id={Id}, To={To}",
                        maxAutoRetries,
                        email.Id,
                        email.To
                    );
                }
            }

            await logRepo.UpdateAsync(email, ct);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Load attachment files from disk given comma-separated URLs.
    /// URLs are expected to be relative paths like /email-attachments/guid.ext
    /// which map to FileHost/email-attachments/guid.ext on disk.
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
                // Extract relative path from URL
                // The static file middleware maps: /files/... URL → FileHost/... on disk
                // So http://host/files/email-attachments/abc.pdf → email-attachments/abc.pdf
                var relativePath = url.TrimStart('/');
                // Handle full URLs by extracting path after host
                if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
                {
                    relativePath = uri.AbsolutePath.TrimStart('/');
                }

                // Strip the "files/" URL prefix since it maps to FileHost/ on disk
                if (relativePath.StartsWith("files/", StringComparison.OrdinalIgnoreCase))
                {
                    relativePath = relativePath.Substring("files/".Length);
                }

                // Try common base paths for the FileHost directory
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
                var contentType = GetContentType(fileName);

                result.Add(new EmailAttachment(fileName, content, contentType));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load attachment: {Url}", url);
            }
        }

        return result;
    }

    private static string GetContentType(string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext switch
        {
            ".pdf" => "application/pdf",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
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
    }
}
