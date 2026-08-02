using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Communication.Infrastructure.Services;

/// <summary>
/// Development SMS sender - logs SMS instead of sending.
/// </summary>
public sealed class DevSmsSender : ISmsSender
{
    private readonly ILogger<DevSmsSender> _logger;

    public DevSmsSender(ILogger<DevSmsSender> logger)
    {
        _logger = logger;
    }

    public Task SendSmsAsync(
        string phoneNumber,
        string message,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogInformation(
            "[DEV SMS] To: {PhoneNumber}, Message: {Message}",
            phoneNumber,
            message
        );
        return Task.CompletedTask;
    }
}
