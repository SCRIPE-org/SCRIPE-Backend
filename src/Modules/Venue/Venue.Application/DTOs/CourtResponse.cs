namespace Venue.Application.DTOs;

/// <summary>
/// API response DTO for Court queries generated via compile-time mapping.
/// </summary>
public class CourtResponse
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string SurfaceType { get; set; } = string.Empty;
    public decimal HourlyRate { get; set; }
    public bool IsIndoor { get; set; }
    public int Capacity { get; set; }
    public bool IsActive { get; set; }
}
