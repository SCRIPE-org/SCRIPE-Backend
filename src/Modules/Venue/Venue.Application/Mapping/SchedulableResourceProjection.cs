using AstraFlow.Mapper;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail projection for <see cref="Domain.Entities.SchedulableResource"/>.
/// </summary>
public class SchedulableResourceProjection
{
    /// <summary>Gets or sets the encrypted schedulable resource identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the encrypted facility resource profile identifier.</summary>
    public string FacilityResourceProfileId { get; set; } = string.Empty;

    /// <summary>Gets or sets the schedulable resource name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional resource description.</summary>
    public string? Description { get; set; }

    /// <summary>Gets or sets the optional encrypted parent schedulable resource identifier.</summary>
    public string? ParentSchedulableResourceId { get; set; }

    /// <summary>Gets or sets a value indicating whether the resource is composite.</summary>
    public bool IsComposite { get; set; }

    /// <summary>Gets or sets the optional named unit label.</summary>
    public string? NamedUnitLabel { get; set; }

    /// <summary>Gets or sets the unit count for the resource.</summary>
    public int UnitCount { get; set; }

    /// <summary>Gets or sets the optional capacity policy configuration.</summary>
    [AstraValueConverter(
        typeof(SchedulableResourceMaps),
        nameof(SchedulableResourceMaps.IdentityCapacity)
    )]
    public CapacityPolicyResponse? Capacity { get; set; }

    /// <summary>Gets or sets the publication lifecycle status.</summary>
    [AstraValueConverter(
        typeof(SchedulableResourceMaps),
        nameof(SchedulableResourceMaps.IdentityPublicationStatus)
    )]
    public PublicationStatus PublicationStatus { get; set; }

    /// <summary>Gets or sets the optional UTC publication timestamp.</summary>
    [AstraValueConverter(
        typeof(SchedulableResourceMaps),
        nameof(SchedulableResourceMaps.IdentityNullableDateTime)
    )]
    public DateTime? PublishedAtUtc { get; set; }

    /// <summary>Gets or sets the optional UTC archival timestamp.</summary>
    [AstraValueConverter(
        typeof(SchedulableResourceMaps),
        nameof(SchedulableResourceMaps.IdentityNullableDateTime)
    )]
    public DateTime? ArchivedAtUtc { get; set; }

    /// <summary>Gets or sets the commercial readiness note.</summary>
    public string CommercialReadinessNote { get; set; } = string.Empty;

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    [AstraValueConverter(
        typeof(SchedulableResourceMaps),
        nameof(SchedulableResourceMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the optional UTC last modification timestamp.</summary>
    [AstraValueConverter(
        typeof(SchedulableResourceMaps),
        nameof(SchedulableResourceMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }

    /// <summary>Gets or sets the optional booking slot policy configuration.</summary>
    [AstraValueConverter(
        typeof(SchedulableResourceMaps),
        nameof(SchedulableResourceMaps.IdentitySlotPolicy)
    )]
    public BookingSlotPolicyResponse? SlotPolicy { get; set; }

    /// <summary>Gets or sets the base64-encoded optimistic concurrency row version token.</summary>
    public string? RowVersionBase64 { get; set; }

    /// <summary>Gets or sets the optional resource image URL.</summary>
    public string? ImageUrl { get; set; }

    /// <summary>Gets or sets the optional serialized photo metadata.</summary>
    public string? PhotoMetadata { get; set; }
}
