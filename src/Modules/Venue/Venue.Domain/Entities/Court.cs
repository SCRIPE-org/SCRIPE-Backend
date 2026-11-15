using Core.Domain.Primitives;

namespace Venue.Domain.Entities;

/// <summary>
/// Domain entity representing a bookable court in the Venue module.
/// Inherits <see cref="AuditableEntity{TId}"/> with a <see cref="Guid"/> identifier and soft-delete audit tracking.
/// </summary>
public class Court : AuditableEntity<Guid>
{
    /// <summary>Gets or sets the display name of the court.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the playing surface type (e.g., Clay, Hard, Panoramic Glass).</summary>
    public string SurfaceType { get; set; } = string.Empty;

    /// <summary>Gets or sets the standard hourly booking rate for the court.</summary>
    public decimal HourlyRate { get; set; }

    /// <summary>Gets or sets a value indicating whether the court is indoors.</summary>
    public bool IsIndoor { get; set; }

    /// <summary>Gets or sets the maximum player capacity for the court.</summary>
    public int Capacity { get; set; }
}
