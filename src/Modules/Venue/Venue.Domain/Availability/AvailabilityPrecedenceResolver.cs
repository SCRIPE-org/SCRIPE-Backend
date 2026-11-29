using Venue.Domain.Entities;

namespace Venue.Domain.Availability;

/// <summary>
/// Pure resolution of Architecture Map §7's availability precedence chain for one resource over
/// one requested interval:
///
///   base calendar → dated exception → blackout → maintenance
///
/// Each later layer overrides the decision of every earlier layer for the portion of the request
/// it overlaps — EXCEPT that a hard block (<see cref="Blackout.HardBlock"/> or
/// <see cref="MaintenanceBlock.HardBlock"/> true) can never be overridden by an opening exception,
/// or by anything else, unless the caller passes <paramref name="privilegedOverride"/> = true (the
/// sensitive override-closure path — not exercised by any Slice B command; a future privileged
/// command is the only intended caller of that flag).
///
/// No I/O. Every input is already loaded by the caller — this is the "pure function, fully
/// unit-testable, no DB" design constraint the Architecture Map (§6.3) requires of the integrity
/// core, applied to the narrower availability-only question "is resource X open during interval Y"
/// that the (out-of-scope) conflict engine's <c>Evaluate()</c> consumes as one of its inputs.
/// </summary>
public static class AvailabilityPrecedenceResolver
{
    /// <summary>
    /// Resolves whether a resource is open over <paramref name="requestedUtc"/> by matching the
    /// local day/time span against base <paramref name="windows"/> and applying exceptions,
    /// blackouts, and maintenance blocks in precedence order.
    /// </summary>
    /// <param name="requestedUtc">The requested UTC half-open interval.</param>
    /// <param name="requestedLocalDayOfWeek">The local day of week corresponding to the request.</param>
    /// <param name="requestedLocalStart">The local start time of the request.</param>
    /// <param name="requestedLocalEnd">The local end time of the request.</param>
    /// <param name="windows">The recurring weekly availability windows for the resource.</param>
    /// <param name="exceptions">Dated availability exceptions overlapping or adjacent to the interval.</param>
    /// <param name="blackouts">Blackout intervals affecting the resource.</param>
    /// <param name="maintenanceBlocks">Maintenance block intervals affecting the resource.</param>
    /// <param name="privilegedOverride">Whether a privileged caller may bypass hard safety blocks.</param>
    /// <returns>The resolved <see cref="AvailabilityResolution"/> across the requested interval.</returns>
    public static AvailabilityResolution Resolve(
        TimeInterval requestedUtc,
        DayOfWeek requestedLocalDayOfWeek,
        TimeOnly requestedLocalStart,
        TimeOnly requestedLocalEnd,
        IReadOnlyList<AvailabilityWindow> windows,
        IReadOnlyList<AvailabilityException> exceptions,
        IReadOnlyList<Blackout> blackouts,
        IReadOnlyList<MaintenanceBlock> maintenanceBlocks,
        bool privilegedOverride = false
    )
    {
        var baseOpen = AvailabilityWindowMatcher.IsOpen(
            windows,
            requestedLocalDayOfWeek,
            requestedLocalStart,
            requestedLocalEnd
        );
        return Resolve(
            requestedUtc,
            baseOpen ? [requestedUtc] : [],
            exceptions,
            blackouts,
            maintenanceBlocks,
            privilegedOverride
        );
    }

    /// <summary>
    /// Resolves every constant-decision segment of the requested interval. This prevents a partial
    /// opening exception from making an otherwise closed request appear fully open.
    /// </summary>
    public static AvailabilityResolution Resolve(
        TimeInterval requestedUtc,
        IReadOnlyList<TimeInterval> baseOpenIntervals,
        IReadOnlyList<AvailabilityException> exceptions,
        IReadOnlyList<Blackout> blackouts,
        IReadOnlyList<MaintenanceBlock> maintenanceBlocks,
        bool privilegedOverride = false
    )
    {
        var boundaries = new SortedSet<DateTime> { requestedUtc.StartUtc, requestedUtc.EndUtc };
        AddBoundaries(boundaries, requestedUtc, exceptions.Select(e => (e.StartUtc, e.EndUtc)));
        AddBoundaries(boundaries, requestedUtc, blackouts.Select(e => (e.StartUtc, e.EndUtc)));
        AddBoundaries(
            boundaries,
            requestedUtc,
            maintenanceBlocks.Select(e => (e.StartUtc, e.EndUtc))
        );
        foreach (var interval in baseOpenIntervals)
        {
            if (interval.Overlaps(requestedUtc))
            {
                boundaries.Add(Max(interval.StartUtc, requestedUtc.StartUtc));
                boundaries.Add(Min(interval.EndUtc, requestedUtc.EndUtc));
            }
        }

        AvailabilityResolution? strongestOpen = null;
        AvailabilityResolution? strongestClosed = null;
        var ordered = boundaries.ToArray();
        for (var i = 0; i < ordered.Length - 1; i++)
        {
            if (ordered[i] >= ordered[i + 1])
                continue;
            var segment = new TimeInterval(ordered[i], ordered[i + 1]);
            var resolution = ResolveSegment(
                segment,
                baseOpenIntervals,
                exceptions,
                blackouts,
                maintenanceBlocks,
                privilegedOverride
            );

            if (resolution.Decision == AvailabilityDecision.Closed)
                strongestClosed = Stronger(strongestClosed, resolution);
            else
                strongestOpen = Stronger(strongestOpen, resolution);
        }

        return strongestClosed
            ?? strongestOpen
            ?? new AvailabilityResolution(
                AvailabilityDecision.Closed,
                AvailabilitySourceLayer.BaseCalendar,
                null,
                false,
                false
            );
    }

    private static AvailabilityResolution ResolveSegment(
        TimeInterval segment,
        IReadOnlyList<TimeInterval> baseOpenIntervals,
        IReadOnlyList<AvailabilityException> exceptions,
        IReadOnlyList<Blackout> blackouts,
        IReadOnlyList<MaintenanceBlock> maintenanceBlocks,
        bool privilegedOverride
    )
    {
        var decision = baseOpenIntervals.Any(i =>
            i.StartUtc <= segment.StartUtc && i.EndUtc >= segment.EndUtc
        )
            ? AvailabilityDecision.Open
            : AvailabilityDecision.Closed;
        var layer = AvailabilitySourceLayer.BaseCalendar;
        string? reason = null;
        var hardEncountered = false;
        var hardOverridden = false;

        var chosen = exceptions
            .Where(e => Overlaps(e.StartUtc, e.EndUtc, segment))
            .OrderByDescending(e => e.Priority)
            .ThenBy(e => e.Id)
            .FirstOrDefault();
        if (chosen is not null)
        {
            decision =
                chosen.Mode == AvailabilityExceptionMode.Open
                    ? AvailabilityDecision.Open
                    : AvailabilityDecision.Closed;
            layer = AvailabilitySourceLayer.Exception;
            reason = chosen.Reason;
        }

        foreach (
            var blackout in blackouts
                .Where(b => Overlaps(b.StartUtc, b.EndUtc, segment))
                .OrderBy(b => b.Id)
        )
        {
            if (blackout.HardBlock)
            {
                hardEncountered = true;
                if (!privilegedOverride)
                    return new AvailabilityResolution(
                        AvailabilityDecision.Closed,
                        AvailabilitySourceLayer.Blackout,
                        blackout.Reason,
                        true,
                        false
                    );
                hardOverridden = true;
                continue;
            }
            decision = AvailabilityDecision.Closed;
            layer = AvailabilitySourceLayer.Blackout;
            reason = blackout.Reason;
        }

        foreach (
            var block in maintenanceBlocks
                .Where(b => Overlaps(b.StartUtc, b.EndUtc, segment))
                .OrderBy(b => b.Id)
        )
        {
            if (block.HardBlock)
            {
                hardEncountered = true;
                if (!privilegedOverride)
                    return new AvailabilityResolution(
                        AvailabilityDecision.Closed,
                        AvailabilitySourceLayer.Maintenance,
                        block.Reason,
                        true,
                        false
                    );
                hardOverridden = true;
                continue;
            }
            decision = AvailabilityDecision.Closed;
            layer = AvailabilitySourceLayer.Maintenance;
            reason = block.Reason;
        }

        return new AvailabilityResolution(decision, layer, reason, hardEncountered, hardOverridden);
    }

    private static AvailabilityResolution Stronger(
        AvailabilityResolution? current,
        AvailabilityResolution candidate
    ) =>
        current is null || Rank(candidate.DecidingLayer) > Rank(current.Value.DecidingLayer)
            ? candidate
            : current.Value with
            {
                HardBlockEncountered =
                    current.Value.HardBlockEncountered || candidate.HardBlockEncountered,
                HardBlockOverridden =
                    current.Value.HardBlockOverridden || candidate.HardBlockOverridden,
            };

    private static int Rank(AvailabilitySourceLayer layer) =>
        layer switch
        {
            AvailabilitySourceLayer.Maintenance => 4,
            AvailabilitySourceLayer.Blackout => 3,
            AvailabilitySourceLayer.Exception => 2,
            _ => 1,
        };

    private static void AddBoundaries(
        SortedSet<DateTime> boundaries,
        TimeInterval requested,
        IEnumerable<(DateTime Start, DateTime End)> candidates
    )
    {
        foreach (var (startRaw, endRaw) in candidates)
        {
            var start = DateTime.SpecifyKind(startRaw, DateTimeKind.Utc);
            var end = DateTime.SpecifyKind(endRaw, DateTimeKind.Utc);
            if (start < requested.EndUtc && requested.StartUtc < end)
            {
                boundaries.Add(Max(start, requested.StartUtc));
                boundaries.Add(Min(end, requested.EndUtc));
            }
        }
    }

    private static DateTime Max(DateTime a, DateTime b) => a >= b ? a : b;

    private static DateTime Min(DateTime a, DateTime b) => a <= b ? a : b;

    private static bool Overlaps(DateTime startUtc, DateTime endUtc, TimeInterval requested)
    {
        var interval = new TimeInterval(
            DateTime.SpecifyKind(startUtc, DateTimeKind.Utc),
            DateTime.SpecifyKind(endUtc, DateTimeKind.Utc)
        );
        return interval.Overlaps(requested);
    }
}
