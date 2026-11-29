using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Define a resource's base weekly availability by creating a new Active
/// <see cref="AvailabilityCalendar"/> with its <see cref="AvailabilityWindow"/> children
/// for an effective date range.
/// </summary>
public sealed record DefineAvailabilityCommand(
    string ResourceId,
    string TimeZoneId,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    IReadOnlyList<AvailabilityWindowInput> Windows
) : ICommand<string>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets or initializes the ambient idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the feature flag required to execute this command.</summary>
    public string RequiredFeatureName => "Venue.Enabled";

    /// <summary>Gets the cache key prefixes invalidated when this command succeeds.</summary>
    public string[] CachePrefixesToInvalidate => ["AvailabilityCalendars:"];
}
