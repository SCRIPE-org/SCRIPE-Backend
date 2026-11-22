namespace OrganizationCore.Application.DTOs;

/// <summary>
/// LegalEntity detail response DTO
/// </summary>
public sealed record LegalEntityResponse(
    string Id,
    string Name,
    string? RegistrationNumber,
    string Country,
    string? DefaultTimeZone,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
