using Core.Application.Abstractions;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// No-op email sender for containers that don't load the Identity module.
/// The Identity module overrides this with SmtpEmailSender or DevEmailSender.
/// </summary>
public sealed class NullEmailSender : IEmailSender
{
    private readonly ILogger<NullEmailSender> _logger;

    public NullEmailSender(ILogger<NullEmailSender> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    /// <remarks>Returns self — NullEmailSender discards all email regardless of role.</remarks>
    public IEmailSender ForRole(EmailSenderRole role) => this;

    public Task SendEmailAsync(
        string recipient,
        string subject,
        string body,
        CancellationToken cancellationToken = default
    )
    {
        return SendEmailAsync(recipient, subject, body, null, null, null, cancellationToken);
    }

    public Task SendEmailAsync(
        string recipient,
        string subject,
        string body,
        IEnumerable<string>? cc,
        IEnumerable<string>? bcc,
        IEnumerable<EmailAttachment>? attachments = null,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogWarning(
            "NullEmailSender: Email to {To} (CC: {CcCount}, BCC: {BccCount}) with subject '{Subject}' was discarded. "
                + "No email provider is configured in this container.",
            recipient,
            cc?.Count() ?? 0,
            bcc?.Count() ?? 0,
            subject
        );
        return Task.CompletedTask;
    }

    public Task SendTemplatedEmailAsync(
        string recipient,
        string templateName,
        IDictionary<string, string> templateData,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogWarning(
            "NullEmailSender: Templated email '{Template}' to {To} was discarded. "
                + "No email provider is configured in this container.",
            templateName,
            recipient
        );
        return Task.CompletedTask;
    }
}
