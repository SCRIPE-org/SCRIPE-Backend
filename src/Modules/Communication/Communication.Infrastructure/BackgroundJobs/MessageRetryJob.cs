using System.Security.Cryptography;
using System.Text;
using Communication.Application.Abstractions;
using Communication.Domain.Entities;
using Communication.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Emails;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;

namespace Communication.Infrastructure.BackgroundJobs;

/// <summary>
/// Represents the MessageRetryJob type.
/// </summary>
public class MessageRetryJob : IAutoRegisteredJob
{
    private static readonly TimeSpan RetryClaimLease = TimeSpan.FromMinutes(15);

    private readonly ICommunicationEmailRetryRepository _retryRepository;
    private readonly ISentEmailLogRepository _logRepository;
    private readonly IDeliveryAttemptRepository _deliveryAttemptRepository;
    private readonly IEmailSender _emailSender;
    private readonly ICommunicationUnitOfWork _unitOfWork;
    private readonly ILogger<MessageRetryJob> _logger;

    public MessageRetryJob(
        ICommunicationEmailRetryRepository retryRepository,
        ISentEmailLogRepository logRepository,
        IDeliveryAttemptRepository deliveryAttemptRepository,
        IEmailSender emailSender,
        ICommunicationUnitOfWork unitOfWork,
        ILogger<MessageRetryJob> logger
    )
    {
        _retryRepository = retryRepository;
        _logRepository = logRepository;
        _deliveryAttemptRepository = deliveryAttemptRepository;
        _emailSender = emailSender;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public string JobId => "communication-message-retry";
    public string CronExpression => "*/5 * * * *"; // Every 5 minutes
    public bool Enabled => true;

    /// <summary>
    /// Template keys whose body carries a single-use credential (reset link, OTP, magic link,
    /// verification link). Re-sending one is unsafe: the token may already have been consumed or
    /// rotated, so the retry either delivers a dead link or re-circulates a live credential that
    /// the original delivery failure was supposed to contain. These are never retried — a failed
    /// token email must be re-triggered by the user asking for a fresh token.
    /// </summary>
    private static readonly HashSet<string> OneTimeTokenTemplateKeys = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "password-reset",
        "email-verification",
        "two-factor-code",
        "magic-link",
    };

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Starting MessageRetryJob...");

        // Fetch failed logs
        // Cross-tenant retry selection is explicit and bounded. The tenant-scoped admin listing
        // is intentionally not used by background workers and cannot starve eligible rows behind
        // non-retryable messages.
        var claimExpiresBefore = DateTime.UtcNow.Subtract(RetryClaimLease);
        var retriableLogs = await _retryRepository.GetRetryableFailedEmailsAsync(
            50,
            OneTimeTokenTemplateKeys,
            claimExpiresBefore,
            ct
        );

        if (retriableLogs.Count == 0)
        {
            _logger.LogInformation("No failed messages to retry.");
            return;
        }

        _logger.LogInformation("Found {Count} failed messages to retry.", retriableLogs.Count);

        foreach (var candidate in retriableLogs)
        {
            var claimedAt = DateTime.UtcNow;
            var log = await _retryRepository.TryClaimFailedEmailRetryAsync(
                candidate.Id,
                candidate.RetryCount,
                OneTimeTokenTemplateKeys,
                claimedAt.Subtract(RetryClaimLease),
                claimedAt,
                ct
            );
            if (log is null)
            {
                _logger.LogDebug(
                    "Retry message {LogId} was claimed by another worker or is no longer eligible.",
                    candidate.Id
                );
                continue;
            }

            _logger.LogInformation(
                "Retrying message {LogId} to {RecipientHash} (Attempt {AttemptNumber})",
                log.Id,
                HashRecipient(log.To),
                log.RetryCount
            );

            var attempt = new DeliveryAttempt
            {
                Id = Guid.NewGuid(),
                SentEmailLogId = log.Id,
                AttemptNumber = log.RetryCount,
                AttemptedAt = DateTime.UtcNow,
            };

            try
            {
                var sender = _emailSender.ForRole(log.SenderRole);
                await sender.SendEmailAsync(
                    log.To,
                    log.Subject,
                    log.Body,
                    SplitAddresses(log.Cc),
                    SplitAddresses(log.Bcc),
                    null,
                    ct
                );

                log.Status = EmailDeliveryStatus.Sent;
                log.SentAt = DateTime.UtcNow;
                log.ErrorMessage = null;
                attempt.IsSuccessful = true;
                attempt.ResultCode = "200";
                attempt.ResultMessage = "Success on retry";
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to send email {LogId} to {RecipientHash} during retry",
                    log.Id,
                    HashRecipient(log.To)
                );
                log.Status = EmailDeliveryStatus.Failed;
                log.ErrorMessage = ex.Message;
                attempt.IsSuccessful = false;
                attempt.ResultCode =
                    ex is EmailDeliveryException emailEx && emailEx.StatusCode.HasValue
                        ? ((int)emailEx.StatusCode.Value).ToString()
                        : "500";
                attempt.ResultMessage = ex.Message;
            }

            await _deliveryAttemptRepository.AddAsync(attempt, ct);
            _retryRepository.ReleaseFailedEmailRetryClaim(log);
            await _logRepository.UpdateAsync(log, ct);
            // Persist each delivery outcome before attempting the next provider side effect. If a
            // later send or database operation fails, completed attempt records are not lost as a
            // batch. A provider-accepted send followed by a process crash remains at-least-once.
            await _unitOfWork.SaveChangesAsync(ct);
        }

        _logger.LogInformation("MessageRetryJob completed.");
    }

    private static string[]? SplitAddresses(string? addresses) =>
        string.IsNullOrWhiteSpace(addresses)
            ? null
            : addresses.Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            );

    /// <summary>
    /// Recipient addresses are PII and must not reach the logs in clear text. This emits a stable
    /// truncated digest so retries of the same message can still be correlated across log lines.
    /// </summary>
    private static string HashRecipient(string? recipient)
    {
        if (string.IsNullOrWhiteSpace(recipient))
            return "(none)";

        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(recipient.Trim().ToLowerInvariant()));
        return Convert.ToHexString(digest, 0, 6);
    }
}
