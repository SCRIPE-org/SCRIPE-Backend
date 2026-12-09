using Core.Application.Abstractions;
using Core.Application.Common;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Fail-closed fallback <see cref="ISmsSender"/> registered when the <c>Communication</c> module
/// is not deployed on a host role. Prevents split-host DI activation failures while refusing
/// unconfigured SMS delivery attempts cleanly.
/// </summary>
public sealed class NullSmsSender : ISmsSender
{
    private readonly ILogger<NullSmsSender> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="NullSmsSender"/>.
    /// </summary>
    public NullSmsSender(ILogger<NullSmsSender> logger)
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
        _logger.LogWarning(
            "NullSmsSender: SMS delivery attempted without an active Communication SMS provider."
        );
        throw new ServiceUnavailableException(
            "SMS delivery service is not configured in this host role."
        );
    }
}
