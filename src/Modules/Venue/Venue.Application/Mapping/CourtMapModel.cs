namespace Venue.Application.Mapping;

/// <summary>
/// Flat mapping bridge model for <see cref="Venue.Domain.Entities.Court"/>.
/// Directly inherits <see cref="object"/> for zero-allocation compile-time <c>[AstraGenerateMapping]</c> code generation.
/// </summary>
public sealed class CourtMapModel
{
    /// <summary>Gets or sets the unique court identifier.</summary>
    public Guid Id { get; set; }

    /// <summary>Gets or sets the display name of the court.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the playing surface type.</summary>
    public string SurfaceType { get; set; } = string.Empty;

    /// <summary>Gets or sets the hourly booking rate.</summary>
    public decimal HourlyRate { get; set; }

    /// <summary>Gets or sets a value indicating whether the court is indoors.</summary>
    public bool IsIndoor { get; set; }

    /// <summary>Gets or sets the maximum player capacity.</summary>
    public int Capacity { get; set; }

    /// <summary>Gets or sets a value indicating whether the court is active.</summary>
    public bool IsActive { get; set; }
}
