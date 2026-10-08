namespace Venue.Domain.Entities;

/// <summary>How concurrent usage is allocated against a leaf <see cref="SchedulableResource"/>.</summary>
/// <summary>
/// Represents the ResourceAllocationMode type.
/// </summary>
public enum ResourceAllocationMode
{
    /// <summary>The whole resource is allocated to one booking at a time.</summary>
    SingleUnit = 0,

    /// <summary>Up to <see cref="CapacityPolicy.MaxConcurrentUsage"/> interchangeable named units may be booked concurrently.</summary>
    PooledUnits = 1,
}
