using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Flat <see cref="Domain.Entities.AvailabilityCalendar"/> projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class AvailabilityCalendarModel
{
    /// <summary>Encrypted availability calendar identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Encrypted owning schedulable resource identifier.</summary>
    public string ResourceId { get; set; } = string.Empty;

    /// <summary>IANA timezone identifier used to evaluate local weekly windows.</summary>
    public string TimeZoneId { get; set; } = string.Empty;

    /// <summary>UTC effective start timestamp of the calendar.</summary>
    public DateTime EffectiveFrom { get; set; }

    /// <summary>Optional UTC effective end timestamp of the calendar.</summary>
    public DateTime? EffectiveTo { get; set; }

    /// <summary>Lifecycle status of the availability calendar.</summary>
    public AvailabilityCalendarStatus Status { get; set; }

    /// <summary>Ordered recurring weekly opening windows.</summary>
    public IReadOnlyList<AvailabilityWindowResponse> Windows { get; set; } = [];

    /// <summary>Monotonic domain concurrency version counter.</summary>
    public long Version { get; set; }

    /// <summary>UTC timestamp when the calendar was created.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Optional UTC timestamp when the calendar was last modified.</summary>
    public DateTime? ModifiedAt { get; set; }

    /// <summary>Base64-encoded optimistic concurrency row version token.</summary>
    public string? RowVersionBase64 { get; set; }
}
