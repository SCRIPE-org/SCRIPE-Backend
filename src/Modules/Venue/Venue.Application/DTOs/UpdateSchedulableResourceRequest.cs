using System.ComponentModel.DataAnnotations;
using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>Request DTO for updating a schedulableResource. FacilityResourceProfileId is immutable.</summary>
/// <summary>
/// Represents the UpdateSchedulableResourceRequest type.
/// </summary>
public sealed record UpdateSchedulableResourceRequest(
    [Required] [MaxLength(200)] string Name,
    [MaxLength(1000)] string? Description,
    string? ParentSchedulableResourceId,
    bool IsComposite,
    [MaxLength(100)] string? NamedUnitLabel,
    int UnitCount,
    ResourceAllocationMode AllocationMode,
    int MaxConcurrentUsage,
    BookingSlotPolicyInput? SlotPolicy = null,
    string? ImageUrl = null,
    string? PhotoMetadata = null
)
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
