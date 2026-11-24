using Core.Application.Abstractions;
using Core.Application.Emails;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Background worker that processes in-memory queued emails with bounded exponential retry
/// for transient errors, fast-fail on permanent rejections, PII masking, and telemetry.
/// </summary>
public sealed class EmailQueueWorker : BackgroundService
{
    private const int MaxSendAttempts = 3;
    private static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(3),
    ];

    private readonly IEmailQueue _emailQueue;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<EmailQueueWorker> _logger;
    private readonly IHostEnvironment? _hostEnvironment;
    private readonly Func<TimeSpan, CancellationToken, Task> _delayAsync;

    public EmailQueueWorker(
        IEmailQueue emailQueue,
        IServiceProvider serviceProvider,
        ILogger<EmailQueueWorker> logger,
        IHostEnvironment? hostEnvironment = null,
        Func<TimeSpan, CancellationToken, Task>? delayAsync = null
    )
    {
        _emailQueue = emailQueue;
        _serviceProvider = serviceProvider;
        _logger = logger;
        _hostEnvironment = hostEnvironment;
        _delayAsync = delayAsync ?? Task.Delay;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Email queue worker started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var message = await _emailQueue.DequeueAsync(stoppingToken);
                if (message is null)
                {
                    continue;
                }

                await ProcessEmailAsync(message, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing email from queue");
                await _delayAsync(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }

        _logger.LogInformation("Email queue worker stopped");
    }

    public async Task ProcessEmailAsync(EmailMessage message, CancellationToken ct)
    {
        var maskedRecipient = LogPiiMasker.MaskEmail(message.To);

        for (var attempt = 1; attempt <= MaxSendAttempts; attempt++)
        {
            using var scope = _serviceProvider.CreateScope();
            var emailSender = scope.ServiceProvider.GetRequiredService<IEmailSender>();

            try
            {
                var sender = emailSender.ForRole(message.SenderRole);
                if (!string.IsNullOrEmpty(message.TemplateName) && message.TemplateData is not null)
                {
                    await sender.SendTemplatedEmailAsync(
                        message.To,
                        message.TemplateName,
                        message.TemplateData,
                        ct
                    );
                }
                else
                {
                    await sender.SendEmailAsync(message.To, message.Subject, message.Body, ct);
                }

                _logger.LogInformation(
                    "Queued email sent to {Recipient} (Role: {Role}, Attempt: {Attempt})",
                    maskedRecipient,
                    message.SenderRole,
                    attempt
                );
                return;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
                when (ex is PermanentEmailDeliveryException
                    || ex is EmailDeliveryException { IsTransient: false }
                )
            {
                EmailJobProcessor.RecordFailureTelemetry(ex, message.SenderRole);
                if (_hostEnvironment?.IsDevelopment() == true)
                {
                    _logger.LogWarning(
                        ex,
                        "[DEV EMAIL QUEUE FALLBACK] Permanent email failure for {Recipient} (Role: {Role}); skipping retry.",
                        maskedRecipient,
                        message.SenderRole
                    );
                }
                else
                {
                    _logger.LogError(
                        ex,
                        "Permanent email failure for {Recipient} (Role: {Role}); skipping retry.",
                        maskedRecipient,
                        message.SenderRole
                    );
                }
                return;
            }
            catch (Exception ex)
            {
                EmailJobProcessor.RecordFailureTelemetry(ex, message.SenderRole);

                if (attempt >= MaxSendAttempts)
                {
                    if (_hostEnvironment?.IsDevelopment() == true)
                    {
                        _logger.LogWarning(
                            ex,
                            "[DEV EMAIL QUEUE FALLBACK] Failed to send queued email to {Recipient} after {Attempts} attempts.",
                            maskedRecipient,
                            attempt
                        );
                    }
                    else
                    {
                        _logger.LogError(
                            ex,
                            "Failed to send queued email to {Recipient} after {Attempts} attempts.",
                            maskedRecipient,
                            attempt
                        );
                    }
                    return;
                }

                var delay = RetryDelays[Math.Min(attempt - 1, RetryDelays.Length - 1)];
                _logger.LogWarning(
                    ex,
                    "Transient email send failure for {Recipient} (Attempt {Attempt}/{MaxAttempts}); retrying in {DelayMs}ms.",
                    maskedRecipient,
                    attempt,
                    MaxSendAttempts,
                    (int)delay.TotalMilliseconds
                );
                await _delayAsync(delay, ct);
            }
        }
    }
}
