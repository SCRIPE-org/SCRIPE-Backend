using System.ComponentModel.DataAnnotations;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Request DTO for creating a dated availability exception for a resource.</summary>
public sealed record CreateAvailabilityExceptionRequest(
    [Required] string ResourceId,
    [Required] string TimeZoneId,
    DateTime StartLocal,
    DateTime EndLocal,
    AvailabilityExceptionMode Mode,
    [Required] string Reason,
    int Priority
);
