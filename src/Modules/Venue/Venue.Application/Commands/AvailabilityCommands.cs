using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Venue.Domain.Entities;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>One weekly recurring opening window submitted as part of <see cref="DefineAvailabilityCommand"/>.</summary>
/// <summary>
/// Represents the AvailabilityWindowInput type.
/// </summary>
public sealed record AvailabilityWindowInput(
    DayOfWeek DayOfWeek,
    TimeOnly StartLocal,
    TimeOnly EndLocal,
    int? CapacityOverride
);

/// <summary>
/// Define a resource's base weekly availability: creates a new Active
/// <see cref="Venue.Domain.Entities.AvailabilityCalendar"/> with its
/// <see cref="AvailabilityWindow"/> children for an effective date range. This is layer 1 of
/// Architecture Map §7's precedence chain. Create-only for Slice B — updating or archiving an
/// existing calendar is a later work package; calling this again for a resource with a
/// non-overlapping effective range is how a future pattern change is introduced without losing
/// history.
/// </summary>
public sealed record DefineAvailabilityCommand(
    string ResourceId,
    string TimeZoneId,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    IReadOnlyList<AvailabilityWindowInput> Windows
) : ICommand<string>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["AvailabilityCalendars:"];
}

/// <summary>Atomically replaces an existing calendar's complete recurring pattern.</summary>
/// <summary>
/// Represents the ReplaceAvailabilityCalendarCommand type.
/// </summary>
public sealed record ReplaceAvailabilityCalendarCommand(
    string CalendarId,
    string TimeZoneId,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    IReadOnlyList<AvailabilityWindowInput> Windows,
    long ExpectedVersion
) : ICommand, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["AvailabilityCalendars:"];
}

/// <summary>
/// Create a dated <see cref="Venue.Domain.Entities.AvailabilityException"/> —
/// layer 2 of Architecture Map §7's precedence chain. <paramref name="StartLocal"/>/
/// <paramref name="EndLocal"/> are the operator's local wall-clock entry in
/// <paramref name="TimeZoneId"/>, converted to UTC via the Core time/timezone kernel. Per §7, an
/// opening exception (<see cref="AvailabilityExceptionMode.Open"/>) can never be created over an
/// existing hard-blocking Blackout or MaintenanceBlock — this command never grants the privileged
/// override that would allow it; that is a separate, more sensitive command outside Slice B.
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
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["AvailabilityExceptions:"];
}
