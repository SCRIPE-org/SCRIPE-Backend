namespace Venue.Domain.Entities;

/// <summary>
/// Domain model representing a cluster of courts in the Venue module.
/// Structured for AstraFlow 2.3.0 collection mapping projections via [AstraGenerateMapping].
/// </summary>
public class CourtCluster
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public List<string> SurfaceTypes { get; set; } = new();
    public List<Court> Courts { get; set; } = new();
}
