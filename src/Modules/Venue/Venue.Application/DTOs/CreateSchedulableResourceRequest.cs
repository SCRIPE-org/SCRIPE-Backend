using System.ComponentModel.DataAnnotations;
using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>Request DTO for creating a schedulableResource.</summary>
/// <summary>
/// Represents the CreateSchedulableResourceRequest type.
/// </summary>
public sealed record CreateSchedulableResourceRequest(
    [Required] string FacilityResourceProfileId,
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
);
