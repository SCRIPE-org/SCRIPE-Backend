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
/// Retries failed non-auth, non-token emails with atomic claim leases and fast-fail on permanent rejections.
/// </summary>
public class MessageRetryJob : IAutoRegisteredJob
{
    private const int MaxRetryAttempts = 3;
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
    public string CronExpression => "*/5 * * * *";
    public bool Enabled => true;

    /// <summary>
    /// Template keys whose body carries a single-use credential across PascalCase, kebab-case,
    /// and snake_case conventions. Delegated to <see cref="EmailSecurityPolicies.OneTimeTokenTemplateKeys"/>.
    /// </summary>
    public static IReadOnlyCollection<string> OneTimeTokenTemplateKeys =>
        EmailSecurityPolicies.OneTimeTokenTemplateKeys;

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Starting MessageRetryJob...");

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
            if (
                candidate.SenderRole == EmailSenderRole.Auth
                || EmailSecurityPolicies.IsOneTimeTokenTemplate(candidate.TemplateKey)
            )
            {
                continue;
            }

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
                log.ErrorMessage = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;

                // Fast-fail permanent credential/payload rejections so they are not retried again.
                if (
                    ex is PermanentEmailDeliveryException
                    || ex is EmailDeliveryException { IsTransient: false }
                )
                {
                    log.RetryCount = Math.Max(log.RetryCount, MaxRetryAttempts);
                }

                attempt.IsSuccessful = false;
                attempt.ResultCode =
                    ex is EmailDeliveryException emailEx && emailEx.StatusCode.HasValue
                        ? ((int)emailEx.StatusCode.Value).ToString()
                        : "500";
                attempt.ResultMessage = log.ErrorMessage;
            }

            await _deliveryAttemptRepository.AddAsync(attempt, ct);
            _retryRepository.ReleaseFailedEmailRetryClaim(log);
            await _logRepository.UpdateAsync(log, ct);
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

    private static string HashRecipient(string? recipient)
    {
        if (string.IsNullOrWhiteSpace(recipient))
            return "(none)";

        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(recipient.Trim().ToLowerInvariant()));
        return Convert.ToHexString(digest, 0, 6);
    }
}
