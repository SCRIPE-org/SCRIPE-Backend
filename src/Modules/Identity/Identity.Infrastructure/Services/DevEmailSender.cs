using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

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
        _logger.LogInformation(
            "[DEV EMAIL] Role: {Role} | To: {To}, CC: {Cc}, BCC: {Bcc}, Attachments: {AttCount}, Subject: {Subject}, Body: {Body}",
            _role,
            recipient,
            cc != null ? string.Join(", ", cc) : "(none)",
            bcc != null ? string.Join(", ", bcc) : "(none)",
            attachments?.Count() ?? 0,
            subject,
            body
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
        _logger.LogInformation(
            "[DEV EMAIL] Role: {Role} | To: {To}, Template: {Template}, Data: {Data}",
            _role,
            recipient,
            templateName,
            string.Join(", ", templateData.Select(kv => $"{kv.Key}={kv.Value}"))
        );
        return Task.CompletedTask;
    }
}
