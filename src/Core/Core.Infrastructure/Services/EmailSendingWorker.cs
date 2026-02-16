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
                    null,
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
                email.Status = EmailDeliveryStatus.Failed;
                email.ErrorMessage = ex.Message;

                _logger.LogError(ex, "Failed to send email: Id={Id}, To={To}", email.Id, email.To);
            }

            await logRepo.UpdateAsync(email, ct);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }
}
