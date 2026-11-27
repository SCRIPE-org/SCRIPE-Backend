using Core.Application.Abstractions;
using Core.Application.Common;
using Microsoft.Extensions.Logging;

namespace Communication.Infrastructure.Services;

/// <summary>
/// Fail-closed SMS sender registered when <c>Sms:Mode</c> is <c>Disabled</c> (default outside Development).
/// Rejects delivery attempts with <see cref="ServiceUnavailableException"/> (mapped to HTTP 503).
/// </summary>
public sealed class DisabledSmsSender : ISmsSender
{
    private readonly ILogger<DisabledSmsSender> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="DisabledSmsSender"/> class.
    /// </summary>
    public DisabledSmsSender(ILogger<DisabledSmsSender> logger)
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
        _logger.LogWarning("SMS delivery attempted while Sms:Mode is Disabled.");
        throw new ServiceUnavailableException("SMS delivery service is disabled.");
    }
}
