using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Scheduling;
using Core.Domain.Primitives;
using ResourceSchedulingBooking.Application.Abstractions;
using ResourceSchedulingBooking.Domain.Availability;
using ResourceSchedulingBooking.Domain.ConflictEngine;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Application.Services;

/// <summary>
/// Default <see cref="IAvailabilityProjectionResolver"/>: loads the resource's Active calendar
/// (and its windows) plus any exceptions/blackouts/maintenance overlapping the requested interval,
/// then delegates the actual precedence decision to the sibling work package's pure
/// <see cref="AvailabilityPrecedenceResolver"/> — this class never re-implements that logic, only
/// gathers its inputs and maps its output.
/// </summary>
public sealed class AvailabilityProjectionResolver : IAvailabilityProjectionResolver
{
    private readonly IAvailabilityCalendarRepository _calendarRepository;
    private readonly IAvailabilityWindowRepository _windowRepository;
    private readonly IAvailabilityExceptionRepository _exceptionRepository;
    private readonly IBlackoutRepository _blackoutRepository;
    private readonly IMaintenanceBlockRepository _maintenanceRepository;
    private readonly ILocalizer _l;

    public AvailabilityProjectionResolver(
        IAvailabilityCalendarRepository calendarRepository,
        IAvailabilityWindowRepository windowRepository,
        IAvailabilityExceptionRepository exceptionRepository,
        IBlackoutRepository blackoutRepository,
        IMaintenanceBlockRepository maintenanceRepository,
        ILocalizer localizer)
    {
        _calendarRepository = calendarRepository;
        _windowRepository = windowRepository;
        _exceptionRepository = exceptionRepository;
        _blackoutRepository = blackoutRepository;
        _maintenanceRepository = maintenanceRepository;
        _l = localizer;
    }

    public async Task<Result<AvailabilityProjection>> ResolveAsync(
        Guid resourceId, TimeInterval interval, CancellationToken ct = default)
    {
        var calendar = await _calendarRepository.GetActiveForResourceAsync(resourceId, interval.StartUtc, ct);

        // No base calendar covering this instant at all — the resource has no open availability
        // (AvailabilityProjection.Closed), matching AvailabilityPrecedenceResolver's own
        // "no matching window => Closed" layer-1 behaviour.
        if (calendar is null)
        {
            return Result.Success(AvailabilityProjection.Closed(resourceId));
        }

        var tzResult = TimeZoneContext.Create(calendar.TimeZoneId);
        if (!tzResult.IsSuccess)
        {
            // The calendar's own timezone id was validated when it was created
            // (DefineAvailabilityCommandHandler); this branch is defensive, not expected to be
            // reachable in practice.
            return tzResult.Error;
        }

        var tz = tzResult.Value;
        var localStart = tz.ToLocal(interval.StartUtc);
        var localEnd = tz.ToLocal(interval.EndUtc);

        // AvailabilityPrecedenceResolver.Resolve takes one local day-of-week/start/end triple,
        // matching AvailabilityWindow's own "a window does not cross local midnight" constraint.
        // A booking request whose local start and end fall on different calendar dates is a real,
        // documented Slice B limitation (see work-package report) rather than a silent
        // approximation — reject it with a clear, typed validation error instead of guessing which
        // day's windows should govern it.
        if (localStart.Date != localEnd.Date)
        {
            return Error.Validation(ErrorCodes.Range, _l["booking.crossMidnightNotSupported"]);
        }

        var windows = await _windowRepository.GetByCalendarIdAsync(calendar.Id, ct);
        var exceptions = await _exceptionRepository.GetOverlappingAsync(resourceId, interval.StartUtc, interval.EndUtc, ct);
        var blackouts = await _blackoutRepository.GetOverlappingAsync(resourceId, interval.StartUtc, interval.EndUtc, ct);
        var maintenanceBlocks = await _maintenanceRepository.GetOverlappingAsync(resourceId, interval.StartUtc, interval.EndUtc, ct);

        var resolution = AvailabilityPrecedenceResolver.Resolve(
            interval,
            localStart.DayOfWeek,
            TimeOnly.FromDateTime(localStart),
            TimeOnly.FromDateTime(localEnd),
            windows,
            exceptions,
            blackouts,
            maintenanceBlocks);

        // The projection deliberately claims openness for exactly the requested interval, never
        // more — ConflictEvaluator.Evaluate only needs "does the union of open intervals fully
        // cover what was asked", and claiming a broader window here would be unearned (this
        // resolver was never asked whether the resource is open at any OTHER instant).
        return Result.Success(resolution.Decision == AvailabilityDecision.Open
            ? new AvailabilityProjection(resourceId, new[] { interval })
            : AvailabilityProjection.Closed(resourceId));
    }
}
