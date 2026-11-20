namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>
/// Deterministic seed specification for a tenant venue, facility, resource, and availability calendar entry.
/// </summary>
internal sealed record SeedResourceConfig
{
    /// <summary>Gets the target tenant identifier.</summary>
    public required Guid TenantId { get; init; }

    /// <summary>Gets the site identifier owning the venue profile.</summary>
    public required Guid SiteId { get; init; }

    /// <summary>Gets the unique venue profile code.</summary>
    public required string VenueCode { get; init; }

    /// <summary>Gets the bilingual venue profile display name.</summary>
    public required string VenueName { get; init; }

    /// <summary>Gets the facility identifier.</summary>
    public required Guid FacilityId { get; init; }

    /// <summary>Gets the unique facility code.</summary>
    public required string FacilityCode { get; init; }

    /// <summary>Gets the bilingual facility display name.</summary>
    public required string FacilityName { get; init; }

    /// <summary>Gets the schedulable resource code key.</summary>
    public required string ResourceCode { get; init; }

    /// <summary>Gets the schedulable resource display name.</summary>
    public required string ResourceName { get; init; }

    /// <summary>Gets the sports/activity kind classification code.</summary>
    public required string KindCode { get; init; }

    /// <summary>Gets the IANA time zone identifier for the venue calendar.</summary>
    public required string TimeZone { get; init; }

    /// <summary>Gets the representative image URL for the resource.</summary>
    public required string ImageUrl { get; init; }

    /// <summary>Optional deterministic identifier for the schedulable resource.</summary>
    public Guid? ResourceId { get; init; }
}
