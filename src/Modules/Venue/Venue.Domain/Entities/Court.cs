namespace Venue.Domain.Entities;

/// <summary>
/// Domain model representing a bookable court in the Venue module.
/// Structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Directly inherits from System.Object per AFM001 generator specification.
/// </summary>
public class Court
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string SurfaceType { get; set; } = string.Empty;
    public decimal HourlyRate { get; set; }
    public bool IsIndoor { get; set; }
    public int Capacity { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
