namespace OrganizationCore.Application.DTOs;

/// <summary>
/// Branch detail response DTO
/// </summary>
public sealed record BranchResponse(
    string Id,
    string Name,
    string BusinessUnitId,
    string? TimeZone,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
