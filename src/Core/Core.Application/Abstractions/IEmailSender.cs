namespace Core.Application.Abstractions;

/// <summary>
/// Email sending service abstraction.
///
/// Enterprise-scale named sender pattern:
/// Call <see cref="ForRole"/> to get a scoped sender whose <c>From:</c> address
/// matches the alias configured for that role (e.g. auth@, sales@, billing@).
/// All roles share a single SMTP credential via Google Workspace "Send As" aliases.
/// </summary>
public interface IEmailSender
{
    /// <summary>
    /// Returns a sender scoped to the given role, overriding the From: address
    /// to the alias configured for that role in <c>Email:Senders:{Role}</c>.
    /// Falls back to the primary <c>Email:FromEmail</c> if no alias is configured.
    /// </summary>
    IEmailSender ForRole(EmailSenderRole role);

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

