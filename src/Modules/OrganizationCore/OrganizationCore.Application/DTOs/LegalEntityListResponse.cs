namespace OrganizationCore.Application.DTOs;

/// <summary>
/// LegalEntity list response DTO (used in paginated lists)
/// </summary>
public sealed record LegalEntityListResponse(
    string Id,
    string Name,
    string? RegistrationNumber,
    string Country,
    string? DefaultTimeZone
);
