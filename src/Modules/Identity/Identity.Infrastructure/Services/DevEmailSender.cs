using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Development email sender - logs emails instead of sending.
/// </summary>
public sealed class DevEmailSender : IEmailSender
{
    private readonly ILogger<DevEmailSender> _logger;

    public DevEmailSender(ILogger<DevEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendEmailAsync(
        string to,
        string subject,
        string body,
        CancellationToken cancellationToken = default
    )
    {
        return SendEmailAsync(to, subject, body, null, null, null, cancellationToken);
    }

    public Task SendEmailAsync(
        string to,
        string subject,
        string body,
        IEnumerable<string>? cc,
        IEnumerable<string>? bcc,
        IEnumerable<EmailAttachment>? attachments = null,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogInformation(
            "[DEV EMAIL] To: {To}, CC: {Cc}, BCC: {Bcc}, Attachments: {AttCount}, Subject: {Subject}, Body: {Body}",
            to,
            cc != null ? string.Join(", ", cc) : "(none)",
            bcc != null ? string.Join(", ", bcc) : "(none)",
            attachments?.Count() ?? 0,
            subject,
            body
        );
        return Task.CompletedTask;
    }

    public Task SendTemplatedEmailAsync(
        string to,
        string templateName,
        IDictionary<string, string> templateData,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogInformation(
            "[DEV EMAIL] To: {To}, Template: {Template}, Data: {Data}",
            to,
            templateName,
            string.Join(", ", templateData.Select(kv => $"{kv.Key}={kv.Value}"))
        );
        return Task.CompletedTask;
    }
}
