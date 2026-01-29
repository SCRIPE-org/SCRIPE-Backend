namespace Identity.Application.Abstractions;

/// <summary>
/// Email sending service abstraction.
/// </summary>
public interface IEmailSender
{
    /// <summary>
    /// Send an email to the specified recipient.
    /// </summary>
    /// <param name="to">Recipient email address.</param>
    /// <param name="subject">Email subject.</param>
    /// <param name="body">Email body (HTML supported).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task SendEmailAsync(
        string to,
        string subject,
        string body,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Send a templated email.
    /// </summary>
    /// <param name="to">Recipient email address.</param>
    /// <param name="templateName">Template name.</param>
    /// <param name="templateData">Template data dictionary.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task SendTemplatedEmailAsync(
        string to,
        string templateName,
        IDictionary<string, string> templateData,
        CancellationToken cancellationToken = default
    );
}
