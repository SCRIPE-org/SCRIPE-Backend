using Core.Infrastructure.BackgroundJobs;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Application.Abstractions;
using Communication.Domain.Entities;
using Communication.Domain.Interfaces;
using Communication.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Communication.Infrastructure.BackgroundJobs;

public class MessageRetryJob : IAutoRegisteredJob
{
    private readonly ISentEmailLogRepository _logRepository;
    private readonly IDeliveryAttemptRepository _deliveryAttemptRepository;
    private readonly IEmailSender _emailSender;
    private readonly ICommunicationUnitOfWork _unitOfWork;
    private readonly ILogger<MessageRetryJob> _logger;

    public MessageRetryJob(
        ISentEmailLogRepository logRepository,
        IDeliveryAttemptRepository deliveryAttemptRepository,
        IEmailSender emailSender,
        ICommunicationUnitOfWork unitOfWork,
        ILogger<MessageRetryJob> logger)
    {
        _logRepository = logRepository;
        _deliveryAttemptRepository = deliveryAttemptRepository;
        _emailSender = emailSender;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public string JobId => "communication-message-retry";
    public string CronExpression => "*/5 * * * *"; // Every 5 minutes
    public bool Enabled => true;

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Starting MessageRetryJob...");

        // Fetch failed logs
        var (failedLogs, _) = await _logRepository.GetAllAsync(1, 50, null, "Failed", null, null, ct);

        // Filter those with less than 3 retries
        var retriableLogs = failedLogs.Where(l => l.RetryCount < 3).ToList();

        if (retriableLogs.Count == 0)
        {
            _logger.LogInformation("No failed messages to retry.");
            return;
        }

        _logger.LogInformation("Found {Count} failed messages to retry.", retriableLogs.Count);

        foreach (var log in retriableLogs)
        {
            log.RetryCount++;
            _logger.LogInformation("Retrying message {LogId} to {Recipient} (Attempt {AttemptNumber})", 
                log.Id, log.To, log.RetryCount);

            var attempt = new DeliveryAttempt
            {
                Id = Guid.NewGuid(),
                SentEmailLogId = log.Id,
                AttemptNumber = log.RetryCount,
                AttemptedAt = DateTime.UtcNow
            };

            try
            {
                var sender = _emailSender.ForRole(log.SenderRole);
                await sender.SendEmailAsync(log.To, log.Subject, log.Body, ct);

                log.Status = EmailDeliveryStatus.Sent;
                log.SentAt = DateTime.UtcNow;
                log.ErrorMessage = null;
                attempt.IsSuccessful = true;
                attempt.ResultCode = "200";
                attempt.ResultMessage = "Success on retry";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send email to {Recipient} during retry", log.To);
                log.Status = EmailDeliveryStatus.Failed;
                log.ErrorMessage = ex.Message;
                attempt.IsSuccessful = false;
                attempt.ResultCode = "500";
                attempt.ResultMessage = ex.Message;
            }

            await _deliveryAttemptRepository.AddAsync(attempt, ct);
            await _logRepository.UpdateAsync(log, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);
        _logger.LogInformation("MessageRetryJob completed.");
    }
}
