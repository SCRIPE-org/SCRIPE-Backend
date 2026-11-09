namespace Venue.Application.DTOs;

/// <summary>
/// High-throughput internal read-model DTO for Court entities.
/// Fully compatible with compile-time [AstraGenerateMapping] (zero heap allocation overhead).
/// </summary>
public class CourtDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string SurfaceType { get; set; } = string.Empty;
    public decimal HourlyRate { get; set; }
    public bool IsIndoor { get; set; }
    public int Capacity { get; set; }
    public bool IsActive { get; set; }
}
