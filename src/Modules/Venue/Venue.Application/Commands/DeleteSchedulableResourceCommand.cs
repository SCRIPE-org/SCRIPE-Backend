using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>Delete a schedulable resource (soft delete). Blocked while it still has children.</summary>
public sealed record DeleteSchedulableResourceCommand(string Id)
    : ICommand,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <inheritdoc />
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";

    /// <inheritdoc />
    public string[] CachePrefixesToInvalidate => ["SchedulableResources:"];
}
