namespace Hrms.Application.DTOs;

/// <summary>
/// Certification list response DTO (used in paginated lists)
/// </summary>
public sealed record CertificationListResponse(
    string Id,
    string StaffMemberId,
    string Name,
    string? Issuer,
    DateTime IssuedOn,
    DateTime? ExpiresOn
);
