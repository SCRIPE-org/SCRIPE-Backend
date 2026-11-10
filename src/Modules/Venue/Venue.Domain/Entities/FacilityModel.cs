namespace Venue.Domain.Entities;

/// <summary>
/// Domain model for Facility read-side projections and collection mapping via AstraFlow 2.3.0.
/// Structured with zero-inheritance per AFM001 source generator invariants.
/// </summary>
public class FacilityModel
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public List<string> Amenities { get; set; } = new();
    public List<Court> Courts { get; set; } = new();
}
