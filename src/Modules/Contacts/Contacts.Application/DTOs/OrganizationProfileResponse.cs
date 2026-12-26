using AstraFlow.Security;

namespace Contacts.Application.DTOs;

/// <summary>
/// OrganizationProfile detail response DTO
/// </summary>
public sealed record PartyOrganizationResponse(
    string Id,
    string ContactId,
    string LegalName,
    [property: AstraSensitive] string? TaxId,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
