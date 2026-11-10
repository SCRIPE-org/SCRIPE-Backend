namespace Venue.Application.DTOs;

/// <summary>
/// Read-model DTO for Facility entities with collection mapping projections via AstraFlow 2.3.0.
/// </summary>
public class FacilityDto
{
    public string Id { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public List<string> Amenities { get; set; } = new();
    public List<CourtDto> Courts { get; set; } = new();
}
