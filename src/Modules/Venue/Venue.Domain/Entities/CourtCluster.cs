using Core.Domain.Primitives;

namespace Venue.Domain.Entities;

/// <summary>
/// Domain entity representing a cluster of courts in the Venue module.
/// Inherits <see cref="AuditableEntity{TId}"/> and encapsulates its court and surface type collections.
/// </summary>
public class CourtCluster : AuditableEntity<Guid>
{
    private readonly List<string> _surfaceTypes = new();
    private readonly List<Court> _courts = new();

    /// <summary>Gets or sets the display name of the court cluster.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets the read-only collection of surface types available across courts in this cluster.</summary>
    public IReadOnlyCollection<string> SurfaceTypes => _surfaceTypes.AsReadOnly();

    /// <summary>Gets the read-only collection of courts belonging to this cluster.</summary>
    public virtual IReadOnlyCollection<Court> Courts => _courts.AsReadOnly();

    /// <summary>
    /// Adds a single court to the cluster.
    /// </summary>
    /// <param name="court">The court entity to add.</param>
    public void AddCourt(Court court)
    {
        ArgumentNullException.ThrowIfNull(court);
        _courts.Add(court);
    }

    /// <summary>
    /// Adds a sequence of courts to the cluster.
    /// </summary>
    /// <param name="courts">The court entities to add.</param>
    public void AddCourts(IEnumerable<Court> courts)
    {
        ArgumentNullException.ThrowIfNull(courts);
        foreach (var court in courts)
        {
            AddCourt(court);
        }
    }

    /// <summary>
    /// Registers a surface type descriptor for this cluster.
    /// </summary>
    /// <param name="surfaceType">The surface type name to register.</param>
    public void AddSurfaceType(string surfaceType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceType);
        _surfaceTypes.Add(surfaceType);
    }

    /// <summary>
    /// Registers multiple surface type descriptors for this cluster.
    /// </summary>
    /// <param name="surfaceTypes">The surface type names to register.</param>
    public void AddSurfaceTypes(IEnumerable<string> surfaceTypes)
    {
        ArgumentNullException.ThrowIfNull(surfaceTypes);
        foreach (var surfaceType in surfaceTypes)
        {
            AddSurfaceType(surfaceType);
        }
    }
}
