namespace Venue.Application.DTOs;

/// <summary>FacilityResourceProfile detail response DTO.</summary>
public sealed record FacilityResourceProfileResponse(
    string Id,
    string FacilityId,
    string Code,
    string Name,
    string? Description,
    string ResourceKindCode,
    OperatingPolicyResponse? OperatingPolicy,
    IReadOnlyList<UsageTypeInput> UsageTypes,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    byte[]? RowVersion = null
);
