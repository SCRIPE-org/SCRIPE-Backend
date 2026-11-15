namespace Venue.Application.Mapping;

/// <summary>
/// Flat mapping bridge model for <see cref="Venue.Domain.Entities.CourtCluster"/>.
/// Directly inherits <see cref="object"/> for zero-allocation compile-time collection projection.
/// </summary>
public sealed class CourtClusterMapModel
{
    /// <summary>Gets or sets the unique court cluster identifier.</summary>
    public Guid Id { get; set; }

    /// <summary>Gets or sets the display name of the court cluster.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the surface types represented within the cluster.</summary>
    public List<string> SurfaceTypes { get; set; } = new();

    /// <summary>Gets or sets the flat court bridge models contained in the cluster.</summary>
    public List<CourtMapModel> Courts { get; set; } = new();
}
