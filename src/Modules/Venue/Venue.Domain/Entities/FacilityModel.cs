using Core.Domain.Primitives;

namespace Venue.Domain.Entities;

/// <summary>
/// Domain entity for Facility showcase projections uniting facility metadata, amenities, and courts.
/// Inherits <see cref="AuditableEntity{TId}"/> and encapsulates its collections cleanly.
/// </summary>
public class FacilityModel : AuditableEntity<Guid>
{
    private readonly List<string> _amenities = new();
    private readonly List<Court> _courts = new();

    /// <summary>Gets or sets the unique facility code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets the display name of the facility.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional facility description.</summary>
    public string? Description { get; set; }

    /// <summary>Gets the read-only collection of amenities offered by the facility.</summary>
    public IReadOnlyCollection<string> Amenities => _amenities.AsReadOnly();

    /// <summary>Gets the read-only collection of courts hosted within the facility.</summary>
    public virtual IReadOnlyCollection<Court> Courts => _courts.AsReadOnly();

    /// <summary>
    /// Adds a single court to the facility showcase model.
    /// </summary>
    /// <param name="court">The court entity to add.</param>
    public void AddCourt(Court court)
    {
        ArgumentNullException.ThrowIfNull(court);
        _courts.Add(court);
    }

    /// <summary>
    /// Adds a sequence of courts to the facility showcase model.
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
    /// Adds a single amenity descriptor to the facility showcase model.
    /// </summary>
    /// <param name="amenity">The amenity label to add.</param>
    public void AddAmenity(string amenity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(amenity);
        _amenities.Add(amenity);
    }

    /// <summary>
    /// Adds a sequence of amenity descriptors to the facility showcase model.
    /// </summary>
    /// <param name="amenities">The amenity labels to add.</param>
    public void AddAmenities(IEnumerable<string> amenities)
    {
        ArgumentNullException.ThrowIfNull(amenities);
        foreach (var amenity in amenities)
        {
            AddAmenity(amenity);
        }
    }
}
