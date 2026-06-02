namespace Core.Application.Abstractions;

/// <summary>
/// Email sending service abstraction.
/// </summary>
public interface IEmailSender
{
    /// <summary>
    /// Send a simple email to a single recipient.
    /// </summary>
    Task SendEmailAsync(
        string recipient,
        string subject,
        string body,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Send an email with full CC, BCC, and attachment support.
    /// </summary>
    Task SendEmailAsync(
        string recipient,
        string subject,
        string body,
        IEnumerable<string>? cc,
        IEnumerable<string>? bcc,
        IEnumerable<EmailAttachment>? attachments = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Send a templated email.
    /// </summary>
    Task SendTemplatedEmailAsync(
        string recipient,
        string templateName,
        IDictionary<string, string> templateData,
        CancellationToken cancellationToken = default
    );
}

/// <summary>
/// Represents an email attachment.
/// </summary>
public sealed record EmailAttachment(string FileName, byte[] Content, string ContentType);
