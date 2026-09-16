using System.ComponentModel.DataAnnotations;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Request DTO for updating a schedulableResource. FacilityResourceProfileId is immutable.</summary>
public sealed record UpdateSchedulableResourceRequest(
    [Required][MaxLength(200)] string Name,
    [MaxLength(1000)] string? Description,
    string? ParentSchedulableResourceId,
    bool IsComposite,
    [MaxLength(100)] string? NamedUnitLabel,
    int UnitCount,
    ResourceAllocationMode AllocationMode,
    int MaxConcurrentUsage
)
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
