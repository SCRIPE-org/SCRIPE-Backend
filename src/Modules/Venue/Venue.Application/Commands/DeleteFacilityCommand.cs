using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>Delete a facility (soft delete). Blocked while it still owns any resource profile.</summary>
public sealed record DeleteFacilityCommand(string Id)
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
    public string[] CachePrefixesToInvalidate => ["Facilities:"];
}
