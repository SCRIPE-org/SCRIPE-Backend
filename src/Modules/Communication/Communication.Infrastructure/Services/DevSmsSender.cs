using Core.Application.Abstractions;
using Core.Application.Emails;
using Microsoft.Extensions.Logging;

namespace Communication.Infrastructure.Services;

/// <summary>
/// Development SMS sender - logs redacted delivery metadata instead of plaintext OTPs or messages.
/// </summary>
public sealed class DevSmsSender : ISmsSender
{
    private readonly ILogger<DevSmsSender> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="DevSmsSender"/> class.
    /// </summary>
    public DevSmsSender(ILogger<DevSmsSender> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public Task SendSmsAsync(
        string phoneNumber,
        string message,
        CancellationToken cancellationToken = default
    )
    {
        var safeRecipient = EmailHeaderSanitizer.Sanitize(phoneNumber);
        _logger.LogInformation(
            "[DEV SMS] To: {PhoneNumber}, Length: {MessageLength}, Content: [REDACTED]",
            safeRecipient,
            message?.Length ?? 0
        );
        return Task.CompletedTask;
    }
}
