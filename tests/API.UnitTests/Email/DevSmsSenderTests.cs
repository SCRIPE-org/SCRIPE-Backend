using AstraFlow.Assertions;
using Communication.Infrastructure.Services;
using Microsoft.Extensions.Logging;
using Xunit;

namespace API.UnitTests.Email;

/// <summary>
/// Security unit tests verifying <see cref="DevSmsSender"/> redacts SMS OTP/message contents
/// and strips CR/LF log-injection sequences from recipient phone numbers.
/// </summary>
public sealed class DevSmsSenderTests
{
    private sealed class CapturingLogger : ILogger<DevSmsSender>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Entries.Add((logLevel, formatter(state, exception)));
    }

    [Fact]
    public async Task SendSmsAsync_RedactsMessageAndSanitizesCrLfPhoneNumber()
    {
        var logger = new CapturingLogger();
        var sender = new DevSmsSender(logger);

        await sender.SendSmsAsync(
            "+201012345678\r\nForgedLogLine: admin",
            "Your Scripe login code is: 482913. It expires in 10 minutes."
        );

        logger.Entries.Count.Should().Be(1);
        var entry = logger.Entries[0].Message;
        entry.Should().Contain("[REDACTED]");
        entry.Should().NotContain("482913");
        entry.Should().NotContain("login code");
        entry.Should().NotContain("\r");
        entry.Should().NotContain("\n");
    }
}
