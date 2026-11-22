using Core.Domain.Primitives;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;

namespace Venue.Domain.Tests.ConflictEngine;

/// <summary>
/// Small shared fixtures for ConflictEngine tests — plain static helpers, no builder framework
/// or mocking, matching Core.Domain.Tests/TimeIntervalTests.cs's own style for this same
/// TimeInterval primitive. There is nothing to mock: every collaborator here is a real, pure
/// value type.
/// </summary>
internal static class ConflictEngineTestFixtures
{
    /// <summary>All tests anchor to 2026-01-01 UTC (day 2 for cross-midnight cases), matching
    /// TimeIntervalTests.cs's own convention.</summary>
    public static DateTime Utc(int hour, int minute, int day = 1) =>
        new(2026, 1, day, hour, minute, 0, DateTimeKind.Utc);

    /// <summary>A resource open for the entire canonical test day, 2026-01-01T00:00 to 2026-01-02T00:00.</summary>
    public static AvailabilityProjection OpenAllDay(Guid resourceId) =>
        new(resourceId, new[] { new TimeInterval(Utc(0, 0), Utc(0, 0, day: 2)) });

    public static CapacityPolicy Exclusive() =>
        new()
        {
            AllocationMode = ResourceAllocationMode.SingleUnit,
            MaxConcurrentUsage = 1,
            OverbookingAllowed = false,
        };

    public static CapacityPolicy SharedCapacity(
        int maxConcurrentUsage,
        bool overbookingAllowed = false
    ) =>
        new()
        {
            AllocationMode = ResourceAllocationMode.PooledUnits,
            MaxConcurrentUsage = maxConcurrentUsage,
            OverbookingAllowed = overbookingAllowed,
        };
}
