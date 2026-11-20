using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Create a dated <see cref="AvailabilityException"/> overriding recurring availability for a resource.
/// </summary>
public sealed record CreateAvailabilityExceptionCommand(
    string ResourceId,
    string TimeZoneId,
    DateTime StartLocal,
    DateTime EndLocal,
    AvailabilityExceptionMode Mode,
    string Reason,
    int Priority
) : ICommand<string>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets or initializes the ambient idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the feature flag required to execute this command.</summary>
    public string RequiredFeatureName => "Venue.Enabled";

    /// <summary>Gets the cache key prefixes invalidated when this command succeeds.</summary>
    public string[] CachePrefixesToInvalidate => ["AvailabilityExceptions:"];
}
