using Core.Application.Abstractions.Connections;

namespace Core.Application.Services.Connections;

/// <summary>
/// Production <see cref="IConnectorDelayProvider"/> backed by <see cref="Task.Delay(TimeSpan, CancellationToken)"/>.
/// </summary>
public sealed class SystemConnectorDelayProvider : IConnectorDelayProvider
{
    /// <inheritdoc />
    public Task DelayAsync(TimeSpan delay, CancellationToken ct = default) =>
        delay <= TimeSpan.Zero ? Task.CompletedTask : Task.Delay(delay, ct);
}
