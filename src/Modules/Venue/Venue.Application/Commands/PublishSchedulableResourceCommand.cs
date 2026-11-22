using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>
/// Publish a schedulable resource for operational scheduling. Fails with the full unmet
/// checklist (every blocker, not just the first) when any Slice A prerequisite is unmet — see
/// <see cref="Queries.PublicationChecklistReport"/>. This is operational publication only;
/// commercial-booking readiness depends on CatalogPricing (Slice C), not modeled here.
/// </summary>
public sealed record PublishSchedulableResourceCommand(string Id)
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
