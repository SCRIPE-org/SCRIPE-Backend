using AstraFlow.Mapper;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail projection for <see cref="Domain.Entities.SchedulableResource"/>.
/// </summary>
public class SchedulableResourceProjection
{
    public string Id { get; set; } = string.Empty;
    public string FacilityResourceProfileId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ParentSchedulableResourceId { get; set; }
    public bool IsComposite { get; set; }
    public string? NamedUnitLabel { get; set; }
    public int UnitCount { get; set; }

    [AstraValueConverter(
        typeof(SchedulableResourceMaps),
        nameof(SchedulableResourceMaps.IdentityCapacity)
    )]
    public CapacityPolicyResponse? Capacity { get; set; }

    [AstraValueConverter(
        typeof(SchedulableResourceMaps),
        nameof(SchedulableResourceMaps.IdentityPublicationStatus)
    )]
    public PublicationStatus PublicationStatus { get; set; }

    [AstraValueConverter(
        typeof(SchedulableResourceMaps),
        nameof(SchedulableResourceMaps.IdentityNullableDateTime)
    )]
    public DateTime? PublishedAtUtc { get; set; }

    [AstraValueConverter(
        typeof(SchedulableResourceMaps),
        nameof(SchedulableResourceMaps.IdentityNullableDateTime)
    )]
    public DateTime? ArchivedAtUtc { get; set; }

    public string CommercialReadinessNote { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(SchedulableResourceMaps),
        nameof(SchedulableResourceMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(SchedulableResourceMaps),
        nameof(SchedulableResourceMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }

    [AstraValueConverter(
        typeof(SchedulableResourceMaps),
        nameof(SchedulableResourceMaps.IdentitySlotPolicy)
    )]
    public BookingSlotPolicyResponse? SlotPolicy { get; set; }

    public string? RowVersionBase64 { get; set; }
    public string? ImageUrl { get; set; }
    public string? PhotoMetadata { get; set; }
}
