using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Response shape for a leaf resource's capacity policy (null for composite resources).</summary>
public sealed record CapacityPolicyResponse(
    ResourceAllocationMode AllocationMode,
    int MaxConcurrentUsage,
    bool OverbookingAllowed
);
