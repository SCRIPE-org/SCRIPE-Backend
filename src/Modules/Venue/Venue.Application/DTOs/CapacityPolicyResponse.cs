using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>Response shape for a leaf resource's capacity policy (null for composite resources).</summary>
/// <summary>
/// Represents the CapacityPolicyResponse type.
/// </summary>
public sealed record CapacityPolicyResponse(
    ResourceAllocationMode AllocationMode,
    int MaxConcurrentUsage,
    bool OverbookingAllowed
);
