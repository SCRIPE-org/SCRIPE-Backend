using AstraFlow.Mapper;
using Venue.Application.Mapping;

namespace Venue.Application.DTOs;

/// <summary>
/// High-throughput internal read-model DTO for Court entities.
/// Fully compatible with compile-time [AstraGenerateMapping] via <see cref="CourtMapModel"/>.
/// </summary>
public class CourtDto
{
    /// <summary>Gets or sets the unique court identifier.</summary>
    [AstraValueConverter(typeof(CourtMaps), nameof(CourtMaps.IdentityGuid))]
    public Guid Id { get; set; }

    /// <summary>Gets or sets the display name of the court.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the playing surface type.</summary>
    public string SurfaceType { get; set; } = string.Empty;

    /// <summary>Gets or sets the hourly booking rate for the court.</summary>
    public decimal HourlyRate { get; set; }

    /// <summary>Gets or sets a value indicating whether the court is indoors.</summary>
    public bool IsIndoor { get; set; }

    /// <summary>Gets or sets the maximum player capacity.</summary>
    public int Capacity { get; set; }

    /// <summary>Gets or sets a value indicating whether the court is active.</summary>
    public bool IsActive { get; set; }
}
