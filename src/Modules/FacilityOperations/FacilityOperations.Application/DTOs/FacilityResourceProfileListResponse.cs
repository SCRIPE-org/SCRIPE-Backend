namespace FacilityOperations.Application.DTOs;

/// <summary>FacilityResourceProfile list response DTO (used in paginated lists).</summary>
public sealed record FacilityResourceProfileListResponse(
    string Id,
    string FacilityId,
    string Code,
    string Name,
    string? Description,
    string ResourceKindCode,
    OperatingPolicyResponse? OperatingPolicy,
    IReadOnlyList<UsageTypeInput> UsageTypes
);
