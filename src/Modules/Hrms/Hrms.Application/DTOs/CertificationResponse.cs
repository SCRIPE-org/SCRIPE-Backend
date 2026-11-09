namespace Hrms.Application.DTOs;

/// <summary>
/// Certification detail response DTO
/// </summary>
public sealed record CertificationResponse(
    string Id,
    string StaffMemberId,
    string Name,
    string? Issuer,
    DateTime IssuedOn,
    DateTime? ExpiresOn,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
