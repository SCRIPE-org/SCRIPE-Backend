using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Domain.Availability;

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
    public static AvailabilityResolution Resolve(
        TimeInterval requestedUtc,
        DayOfWeek requestedLocalDayOfWeek,
        TimeOnly requestedLocalStart,
        TimeOnly requestedLocalEnd,
        IReadOnlyList<AvailabilityWindow> windows,
        IReadOnlyList<AvailabilityException> exceptions,
        IReadOnlyList<Blackout> blackouts,
        IReadOnlyList<MaintenanceBlock> maintenanceBlocks,
        bool privilegedOverride = false)
    {
        // Layer 1: base calendar.
        var baseOpen = AvailabilityWindowMatcher.IsOpen(windows, requestedLocalDayOfWeek, requestedLocalStart, requestedLocalEnd);
        var decision = baseOpen ? AvailabilityDecision.Open : AvailabilityDecision.Closed;
        var layer = AvailabilitySourceLayer.BaseCalendar;
        string? reason = null;

        // Layer 2: dated exception overrides the base. Highest Priority wins among overlapping
        // exceptions; ties keep whichever was seen first (callers should pass a deterministic order).
        AvailabilityException? chosen = null;
        foreach (var exception in exceptions)
        {
            if (!Overlaps(exception.StartUtc, exception.EndUtc, requestedUtc))
            {
                continue;
            }

            if (chosen is null || exception.Priority > chosen.Priority)
            {
                chosen = exception;
            }
        }

        if (chosen is not null)
        {
            decision = chosen.Mode == AvailabilityExceptionMode.Open ? AvailabilityDecision.Open : AvailabilityDecision.Closed;
            layer = AvailabilitySourceLayer.Exception;
            reason = chosen.Reason;
        }

        // Layer 3: blackout blocks regardless of what the exception decided. A hard block short
        // -circuits immediately unless privilegedOverride is set, per the binding §7 rule.
        var hardEncountered = false;
        var hardOverridden = false;
        foreach (var blackout in blackouts)
        {
            if (!Overlaps(blackout.StartUtc, blackout.EndUtc, requestedUtc))
            {
                continue;
            }

            if (blackout.HardBlock && !privilegedOverride)
            {
                return new AvailabilityResolution(AvailabilityDecision.Closed, AvailabilitySourceLayer.Blackout, blackout.Reason, true, false);
            }

            if (blackout.HardBlock)
            {
                hardEncountered = true;
                hardOverridden = true;
                continue;
            }

            decision = AvailabilityDecision.Closed;
            layer = AvailabilitySourceLayer.Blackout;
            reason = blackout.Reason;
        }

        // Layer 4: maintenance — same treatment, evaluated last.
        foreach (var block in maintenanceBlocks)
        {
            if (!Overlaps(block.StartUtc, block.EndUtc, requestedUtc))
            {
                continue;
            }

            if (block.HardBlock && !privilegedOverride)
            {
                return new AvailabilityResolution(AvailabilityDecision.Closed, AvailabilitySourceLayer.Maintenance, block.Reason, true, false);
            }

            if (block.HardBlock)
            {
                hardEncountered = true;
                hardOverridden = true;
                continue;
            }

            decision = AvailabilityDecision.Closed;
            layer = AvailabilitySourceLayer.Maintenance;
            reason = block.Reason;
        }

        return new AvailabilityResolution(decision, layer, reason, hardEncountered, hardOverridden);
    }

    private static bool Overlaps(DateTime startUtc, DateTime endUtc, TimeInterval requested)
    {
        var interval = new TimeInterval(
            DateTime.SpecifyKind(startUtc, DateTimeKind.Utc),
            DateTime.SpecifyKind(endUtc, DateTimeKind.Utc));
        return interval.Overlaps(requested);
    }
}
