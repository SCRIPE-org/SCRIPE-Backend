using AstraFlow.Security;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// PartyOrganization detail response DTO
/// </summary>
public sealed record PartyOrganizationResponse(
    string Id,
    string PartyId,
    string LegalName,
    [property: AstraSensitive] string? TaxId,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
