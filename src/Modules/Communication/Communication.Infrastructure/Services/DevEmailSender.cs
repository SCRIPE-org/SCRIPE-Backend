using Core.Application.Abstractions;
using Core.Application.Emails;
using Microsoft.Extensions.Logging;

namespace Communication.Infrastructure.Services;

/// <summary>
/// Development email sender — logs emails instead of sending them.
/// ForRole() returns self (no actual address differentiation in dev mode,
/// but the role and From address are logged for traceability).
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
    )
    {
        return SendEmailAsync(recipient, subject, body, null, null, null, cancellationToken);
    }

    /// <summary>
    /// Logs a development email message after sanitizing CR/LF sequences from recipient and subject headers.
    /// </summary>
    /// <param name="recipient">Primary recipient email address.</param>
    /// <param name="subject">Email subject header.</param>
    /// <param name="body">HTML email body content.</param>
    /// <param name="cc">Optional CC recipient addresses.</param>
    /// <param name="bcc">Optional BCC recipient addresses.</param>
    /// <param name="attachments">Optional binary file attachments.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A completed task.</returns>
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
        var safeRecipient = EmailHeaderSanitizer.SanitizeAddress(recipient);
        var safeSubject = EmailHeaderSanitizer.Sanitize(subject);
        _logger.LogInformation(
            "[DEV EMAIL] To: {Recipient} | Subject: {Subject} | Role: {Role} | CC: {CcCount}, BCC: {BccCount}, Attachments: {AttCount}",
            safeRecipient,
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
        var code = templateData.TryGetValue("Code", out var c) ? c : null;
        if (!string.IsNullOrWhiteSpace(code))
        {
            _logger.LogInformation(
                "[DEV EMAIL] To: {Recipient} | Template: {Template} | Role: {Role} | Verification Code: {Code}",
                recipient,
                templateName,
                _role,
                code
            );
        }
        else
        {
            _logger.LogInformation(
                "[DEV EMAIL] To: {Recipient} | Template: {Template} | Role: {Role}",
                recipient,
                templateName,
                _role
            );
        }

        return Task.CompletedTask;
    }
}
