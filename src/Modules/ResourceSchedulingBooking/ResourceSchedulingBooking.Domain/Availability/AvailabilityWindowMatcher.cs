using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Domain.Availability;

/// <summary>
/// Pure base-calendar matching: does any of the given windows cover a local day/time-of-day span.
/// Timezone resolution (UTC → local day-of-week/time-of-day) happens in the Application layer via
/// <c>Core.Application.Scheduling.TimeZoneContext</c> before calling in — Domain has no dependency
/// on Core.Application and only compares already-resolved primitives (same convention as
/// FacilityOperations' <c>OperatingPolicy</c>).
/// </summary>
public static class AvailabilityWindowMatcher
{
    /// <summary>
    /// True when some window in <paramref name="windows"/> is on <paramref name="localDayOfWeek"/>
    /// and fully covers [<paramref name="localStart"/>, <paramref name="localEnd"/>). Does not
    /// handle a span crossing local midnight into a second calendar day — the caller splits such a
    /// request into same-day segments and matches each separately.
    /// </summary>
    public static bool IsOpen(
        IReadOnlyList<AvailabilityWindow> windows,
        DayOfWeek localDayOfWeek,
        TimeOnly localStart,
        TimeOnly localEnd)
    {
        foreach (var window in windows)
        {
            if (window.DayOfWeek != localDayOfWeek)
            {
                continue;
            }

            if (localStart >= window.StartLocal && localEnd <= window.EndLocal)
            {
                return true;
            }
        }

        return false;
    }
}
