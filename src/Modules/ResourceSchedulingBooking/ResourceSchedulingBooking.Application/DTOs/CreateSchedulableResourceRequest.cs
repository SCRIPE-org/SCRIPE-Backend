using System.ComponentModel.DataAnnotations;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Request DTO for creating a schedulableResource.</summary>
public sealed record CreateSchedulableResourceRequest(
    [Required] string FacilityResourceProfileId,
    [Required][MaxLength(200)] string Name,
    [MaxLength(1000)] string? Description,
    string? ParentSchedulableResourceId,
    bool IsComposite,
    [MaxLength(100)] string? NamedUnitLabel,
    int UnitCount,
    ResourceAllocationMode AllocationMode,
    int MaxConcurrentUsage
);
