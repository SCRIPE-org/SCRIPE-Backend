using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Flat <see cref="Domain.Entities.AvailabilityException"/> projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class AvailabilityExceptionModel
{
    /// <summary>Gets or sets the encrypted exception identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the encrypted schedulable resource identifier.</summary>
    public string ResourceId { get; set; } = string.Empty;

    /// <summary>Gets or sets the exception start timestamp in UTC.</summary>
    public DateTime StartUtc { get; set; }

    /// <summary>Gets or sets the exception end timestamp in UTC.</summary>
    public DateTime EndUtc { get; set; }

    /// <summary>Gets or sets the IANA time zone identifier.</summary>
    public string TimeZoneId { get; set; } = string.Empty;

    /// <summary>Gets or sets the exception mode.</summary>
    public AvailabilityExceptionMode Mode { get; set; }

    /// <summary>Gets or sets the human-readable reason for the exception.</summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>Gets or sets the evaluation priority of the exception.</summary>
    public int Priority { get; set; }

    /// <summary>Gets or sets the origin source of the exception.</summary>
    public AvailabilityExceptionSource Source { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the optional UTC last modification timestamp.</summary>
    public DateTime? ModifiedAt { get; set; }
}
