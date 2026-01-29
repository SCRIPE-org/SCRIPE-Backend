using Core.Application.Abstractions;
using Hangfire;

namespace Core.Infrastructure.Services;

/// <summary>
/// Hangfire-backed email queue implementation.
/// Emails are persisted to database and survive restarts.
/// </summary>
public sealed class HangfireEmailQueue : IEmailQueue
{
    public ValueTask QueueEmailAsync(EmailMessage message, CancellationToken ct = default)
    {
        // Enqueue to Hangfire - persisted to database
        BackgroundJob.Enqueue<EmailJobProcessor>(
            processor => processor.SendEmailAsync(
                message.To,
                message.Subject,
                message.Body
            )
        );

        return ValueTask.CompletedTask;
    }

    public ValueTask<EmailMessage?> DequeueAsync(CancellationToken ct)
    {
        // Not used with Hangfire - jobs are processed automatically
        throw new NotSupportedException("Hangfire processes jobs automatically via its own worker");
    }
}
