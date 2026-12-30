namespace Contacts.Application.DTOs;

/// <summary>
/// OrganizationProfile list response DTO (used in paginated lists)
/// </summary>
public sealed record OrganizationProfileListResponse(
    string Id,
    string ContactId,
    string LegalName,
    string? TaxId,
    DateTime CreatedAt
);
