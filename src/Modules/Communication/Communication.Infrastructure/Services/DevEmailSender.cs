using Core.Application.Abstractions;
using Core.Application.Emails;
using Microsoft.Extensions.Logging;

namespace Communication.Infrastructure.Services;

/// <summary>
/// Development email sender — logs emails instead of sending them with PII masking and credential redaction.
/// </summary>
public sealed class DevEmailSender : IEmailSender
{
    private readonly ILogger<DevEmailSender> _logger;
    private readonly EmailSenderRole _role;

    public DevEmailSender(ILogger<DevEmailSender> logger)
    {
        _logger = logger;
        _role = EmailSenderRole.Default;
    }

    private DevEmailSender(ILogger<DevEmailSender> logger, EmailSenderRole role)
    {
        _logger = logger;
        _role = role;
    }

    /// <inheritdoc />
    public IEmailSender ForRole(EmailSenderRole role) => new DevEmailSender(_logger, role);

    public Task SendEmailAsync(
        string recipient,
        string subject,
        string body,
        CancellationToken cancellationToken = default
    ) => SendEmailAsync(recipient, subject, body, null, null, null, cancellationToken);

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
        var maskedRecipient = LogPiiMasker.MaskEmail(recipient);
        var safeSubject = EmailHeaderSanitizer.Sanitize(subject);
        _logger.LogInformation(
            "[DEV EMAIL] To: {Recipient} | Subject: {Subject} | Role: {Role} | CC: {CcCount}, BCC: {BccCount}, Attachments: {AttCount}",
            maskedRecipient,
            safeSubject,
            _role,
            cc?.Count() ?? 0,
            bcc?.Count() ?? 0,
            attachments?.Count() ?? 0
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
        var maskedRecipient = LogPiiMasker.MaskEmail(recipient);
        var safeTemplate = EmailHeaderSanitizer.Sanitize(templateName);
        var hasCredential = EmailSecurityPolicies.HasSensitiveTemplateData(templateData);

        _logger.LogInformation(
            "[DEV EMAIL] To: {Recipient} | Template: {Template} | Role: {Role} | Credential: {CredentialState}",
            maskedRecipient,
            safeTemplate,
            _role,
            hasCredential ? "[REDACTED]" : "none"
        );

        return Task.CompletedTask;
    }
}
