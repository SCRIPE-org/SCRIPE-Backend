namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Abstraction over async retry backoff waiting so retry delays remain fast and deterministic
/// under unit tests.
/// </summary>
public interface IConnectorDelayProvider
{
    /// <summary>Delays asynchronously for <paramref name="delay"/>.</summary>
    Task DelayAsync(TimeSpan delay, CancellationToken ct = default);
}
