using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Scheduling;
using Core.Domain.Primitives;
using Venue.Application.Abstractions;
using Venue.Domain.Availability;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Interfaces;

namespace Venue.Application.Services;

/// <summary>
/// Default <see cref="IAvailabilityProjectionResolver"/>: loads the resource's Active calendar
/// (and its windows) plus any exceptions/blackouts/maintenance overlapping the requested interval,
/// then delegates the actual precedence decision to the sibling work package's pure
/// <see cref="AvailabilityPrecedenceResolver"/> — this class never re-implements that logic, only
/// gathers its inputs and maps its output.
/// </summary>
public sealed class AvailabilityProjectionResolver
    : IAvailabilityProjectionResolver,
        IAvailabilityDecisionResolver
{
    private readonly IAvailabilityCalendarRepository _calendarRepository;
    private readonly IAvailabilityWindowRepository _windowRepository;
    private readonly IAvailabilityExceptionRepository _exceptionRepository;
    private readonly IBlackoutRepository _blackoutRepository;
    private readonly IMaintenanceBlockRepository _maintenanceRepository;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="AvailabilityProjectionResolver"/>.
    /// </summary>
    public AvailabilityProjectionResolver(
        IAvailabilityCalendarRepository calendarRepository,
        IAvailabilityWindowRepository windowRepository,
        IAvailabilityExceptionRepository exceptionRepository,
        IBlackoutRepository blackoutRepository,
        IMaintenanceBlockRepository maintenanceRepository,
        ILocalizer localizer
    )
    {
        _calendarRepository = calendarRepository;
        _windowRepository = windowRepository;
        _exceptionRepository = exceptionRepository;
        _blackoutRepository = blackoutRepository;
        _maintenanceRepository = maintenanceRepository;
        _l = localizer;
    }

    /// <summary>
    /// Resolves a simplified open/closed availability projection for a resource over an interval.
    /// </summary>
    public async Task<Result<AvailabilityProjection>> ResolveAsync(
        Guid resourceId,
        TimeInterval interval,
        CancellationToken ct = default
    )
    {
        var detailed = await ResolveDecisionAsync(resourceId, interval, ct);
        if (!detailed.IsSuccess)
            return detailed.Error;
        return Result.Success(
            detailed.Value.Decision == AvailabilityDecision.Open
                ? new AvailabilityProjection(resourceId, new[] { interval })
                : AvailabilityProjection.Closed(resourceId)
        );
    }

    /// <summary>
    /// Resolves the detailed layered availability decision for a resource over an interval.
    /// </summary>
    public async Task<Result<AvailabilityResolution>> ResolveDecisionAsync(
        Guid resourceId,
        TimeInterval interval,
        CancellationToken ct = default
    )
    {
        var calendar = await _calendarRepository.GetActiveForResourceAsync(
            resourceId,
            interval.StartUtc,
            ct
        );

        // No base calendar covering this instant at all — the resource has no open availability
        // (AvailabilityProjection.Closed), matching AvailabilityPrecedenceResolver's own
        // "no matching window => Closed" layer-1 behaviour.
        if (calendar is null)
        {
            return Result.Success(
                new AvailabilityResolution(
                    AvailabilityDecision.Closed,
                    AvailabilitySourceLayer.BaseCalendar,
                    null,
                    false,
                    false
                )
            );
        }

        if (calendar.EffectiveTo.HasValue && calendar.EffectiveTo.Value < interval.EndUtc)
            return Result.Success(
                new AvailabilityResolution(
                    AvailabilityDecision.Closed,
                    AvailabilitySourceLayer.BaseCalendar,
                    null,
                    false,
                    false
                )
            );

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
        // A booking whose local end falls on the exact midnight boundary of localStart.Date
        // (i.e. localEnd == localStart.Date.AddDays(1)) concludes the operational day cleanly
        // and does not span into the second day's operational hours.
        var isMidnightBoundary = localEnd == localStart.Date.AddDays(1);
        if (localStart.Date != localEnd.Date && !isMidnightBoundary)
        {
            return Error.Validation(ErrorCodes.Range, _l["booking.crossMidnightNotSupported"]);
        }

        var windows = await _windowRepository.GetByCalendarIdAsync(calendar.Id, ct);
        var exceptions = await _exceptionRepository.GetOverlappingAsync(
            resourceId,
            interval.StartUtc,
            interval.EndUtc,
            ct
        );
        var blackouts = await _blackoutRepository.GetOverlappingAsync(
            resourceId,
            interval.StartUtc,
            interval.EndUtc,
            ct
        );
        var maintenanceBlocks = await _maintenanceRepository.GetOverlappingAsync(
            resourceId,
            interval.StartUtc,
            interval.EndUtc,
            ct
        );

        var localDate = DateOnly.FromDateTime(localStart);
        var baseOpenIntervals = new List<TimeInterval>();
        foreach (var window in windows.Where(w => w.DayOfWeek == localStart.DayOfWeek))
        {
            var startResult = tz.ToUtc(localDate.ToDateTime(window.StartLocal));
            if (!startResult.IsSuccess)
                return startResult.Error;

            // When a window reaches the end of the day (23:59, 23:59:59, or TimeOnly.MaxValue),
            // it represents the full-day / midnight boundary [00:00, nextDay 00:00) with zero minute gap.
            var isEndOfDay =
                window.EndLocal == TimeOnly.MaxValue
                || (window.EndLocal.Hour == 23 && window.EndLocal.Minute == 59);
            var localEndDateTime = isEndOfDay
                ? localDate.AddDays(1).ToDateTime(TimeOnly.MinValue)
                : localDate.ToDateTime(window.EndLocal);

            var endResult = tz.ToUtc(localEndDateTime);
            if (!endResult.IsSuccess)
                return endResult.Error;

            var clippedStart =
                startResult.Value > interval.StartUtc ? startResult.Value : interval.StartUtc;
            var clippedEnd = endResult.Value < interval.EndUtc ? endResult.Value : interval.EndUtc;
            if (clippedStart < clippedEnd)
                baseOpenIntervals.Add(new TimeInterval(clippedStart, clippedEnd));
        }

        return Result.Success(
            AvailabilityPrecedenceResolver.Resolve(
                interval,
                baseOpenIntervals,
                exceptions,
                blackouts,
                maintenanceBlocks
            )
        );
    }
}
