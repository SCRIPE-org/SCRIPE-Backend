namespace Venue.Application.DTOs;

/// <summary>
/// Read-model DTO for a CourtCluster demonstrating AstraFlow 2.3.0 collection mapping.
/// </summary>
public class CourtClusterDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<string> SurfaceTypes { get; set; } = new();
    public List<CourtDto> Courts { get; set; } = new();
}
