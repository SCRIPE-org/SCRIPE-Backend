namespace Core.Application.Abstractions;

/// <summary>
/// Email queue for background email processing.
/// </summary>
public interface IEmailQueue
{
    /// <summary>
    /// Queue an email for sending.
    /// </summary>
    ValueTask QueueEmailAsync(EmailMessage message, CancellationToken ct = default);

    /// <summary>
    /// Dequeue the next email to send.
    /// </summary>
    ValueTask<EmailMessage?> DequeueAsync(CancellationToken ct);
}

/// <summary>
/// Email message to be queued.
/// </summary>
public sealed record EmailMessage(
    string To,
    string Subject,
    string Body,
    bool IsHtml = true,
    string? TemplateName = null,
    IDictionary<string, string>? TemplateData = null,
    EmailSenderRole SenderRole = EmailSenderRole.Default
);
