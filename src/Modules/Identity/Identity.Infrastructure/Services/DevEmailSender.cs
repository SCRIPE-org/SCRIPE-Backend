using Identity.Application.Abstractions;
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
        _logger.LogInformation(
            "[DEV EMAIL] To: {To}, Subject: {Subject}, Body: {Body}",
            to,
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
