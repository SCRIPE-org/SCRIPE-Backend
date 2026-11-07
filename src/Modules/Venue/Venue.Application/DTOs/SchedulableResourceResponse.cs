using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>
/// Response DTO for schedulableResource details (GET by ID). <c>CommercialReadinessNote</c> is a
/// fixed explanatory string, not a stored or tested state — commercial-booking readiness depends
/// on CatalogPricing, which does not exist until Slice C. It exists so the distinction between
/// "operationally published" and "commercially bookable" is visible in the API rather than
/// silently absent.
/// </summary>
public sealed record SchedulableResourceResponse(
    string Id,
    string FacilityResourceProfileId,
    string Name,
    string? Description,
    string? ParentSchedulableResourceId,
    bool IsComposite,
    string? NamedUnitLabel,
    int UnitCount,
    CapacityPolicyResponse? Capacity,
    PublicationStatus PublicationStatus,
    DateTime? PublishedAtUtc,
    DateTime? ArchivedAtUtc,
    string CommercialReadinessNote,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    BookingSlotPolicyResponse? SlotPolicy = null,
    byte[]? RowVersion = null,
    string? ImageUrl = null,
    string? PhotoMetadata = null
);
