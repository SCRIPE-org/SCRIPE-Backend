using AstraFlow.Mapper;
using Venue.Application.Mapping;

namespace Venue.Application.DTOs;

/// <summary>
/// Read-model DTO for a CourtCluster demonstrating AstraFlow 2.3.0 collection mapping.
/// </summary>
public class CourtClusterDto
{
    /// <summary>Gets or sets the unique court cluster identifier.</summary>
    [AstraValueConverter(typeof(CourtMaps), nameof(CourtMaps.IdentityGuid))]
    public Guid Id { get; set; }

    /// <summary>Gets or sets the display name of the court cluster.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the list of surface types supported by courts in the cluster.</summary>
    public List<string> SurfaceTypes { get; set; } = new();

    /// <summary>Gets or sets the projected list of courts in the cluster.</summary>
    public List<CourtDto> Courts { get; set; } = new();
}
