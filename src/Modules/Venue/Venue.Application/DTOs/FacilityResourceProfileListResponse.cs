namespace Venue.Application.DTOs;

/// <summary>FacilityResourceProfile list response DTO (used in paginated lists).</summary>
/// <summary>
/// Represents the FacilityResourceProfileListResponse type.
/// </summary>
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
