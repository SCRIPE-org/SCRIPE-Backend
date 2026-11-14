using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Flat <see cref="Domain.Entities.SchedulableResource"/> projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class SchedulableResourceModel
{
    public string Id { get; set; } = string.Empty;
    public string FacilityResourceProfileId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ParentSchedulableResourceId { get; set; }
    public bool IsComposite { get; set; }
    public string? NamedUnitLabel { get; set; }
    public int UnitCount { get; set; }
    public CapacityPolicyResponse? Capacity { get; set; }
    public PublicationStatus PublicationStatus { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public DateTime? ArchivedAtUtc { get; set; }
    public string CommercialReadinessNote { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public BookingSlotPolicyResponse? SlotPolicy { get; set; }
    public string? RowVersionBase64 { get; set; }
    public string? ImageUrl { get; set; }
    public string? PhotoMetadata { get; set; }
}
