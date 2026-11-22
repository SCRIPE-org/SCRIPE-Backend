using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Venue.Application.DTOs;

namespace Venue.Application.Commands;

/// <summary>
/// Atomically replaces an existing availability calendar's complete recurring pattern with
/// optimistic concurrency.
/// </summary>
public sealed record ReplaceAvailabilityCalendarCommand(
    string CalendarId,
    string TimeZoneId,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    IReadOnlyList<AvailabilityWindowInput> Windows,
    long ExpectedVersion,
    byte[]? RowVersion = null
) : ICommand, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets or initializes the ambient idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the feature flag required to execute this command.</summary>
    public string RequiredFeatureName => "Venue.Enabled";

    /// <summary>Gets the cache key prefixes invalidated when this command succeeds.</summary>
    public string[] CachePrefixesToInvalidate => ["AvailabilityCalendars:"];
}
