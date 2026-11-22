using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command payload record used to execute state changes for delete menu override command.
/// Contains fields such as Id, RequiredFeatureName.
/// </summary>
public sealed record DeleteMenuOverrideCommand(Guid Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    /// <summary>
    /// Gets or sets the idempotency key for deduplicating retried requests.
    /// </summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Gets the cache key prefixes invalidated when this command completes (per-user/tenant nav stamped in handler).
    /// </summary>
    public string[] CachePrefixesToInvalidate => [];

    /// <summary>
    /// Gets the feature flag required to execute this command.
    /// </summary>
    public string RequiredFeatureName => "Identity.MenuCustomization.Enabled";
}
