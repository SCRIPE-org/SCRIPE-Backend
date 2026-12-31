using Core.Domain.Enums;

namespace Core.Application.Abstractions;

/// <summary>
/// Resolves the authoritative host webhook execution environment used to isolate
/// outbound webhook dispatch and test pings across <see cref="WebhookEnvironment"/> boundaries.
/// </summary>
public interface IWebhookHostEnvironmentResolver
{
    /// <summary>Authoritative host environment when <see cref="IsConfigurationValid"/> is <see langword="true"/>.</summary>
    WebhookEnvironment CurrentEnvironment { get; }

    /// <summary>
    /// <see langword="false"/> when a non-Development host carries an invalid or missing
    /// <c>Webhooks:HostEnvironment</c> setting. Callers MUST fail closed when <see langword="false"/>.
    /// </summary>
    bool IsConfigurationValid { get; }

    /// <summary>
    /// Indicates whether <c>WebhookSubscription.Environment</c> matching is enforced on dispatch.
    /// Always <see langword="true"/> in Production; defaults to <see langword="true"/> elsewhere.
    /// </summary>
    bool ShouldEnforceMatch { get; }
}
