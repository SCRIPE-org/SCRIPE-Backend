using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Flat <see cref="Domain.Entities.AvailabilityCalendar"/> projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class AvailabilityCalendarModel
{
    public string Id { get; set; } = string.Empty;
    public string ResourceId { get; set; } = string.Empty;
    public string TimeZoneId { get; set; } = string.Empty;
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public AvailabilityCalendarStatus Status { get; set; }
    public IReadOnlyList<AvailabilityWindowResponse> Windows { get; set; } = [];
    public long Version { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}
