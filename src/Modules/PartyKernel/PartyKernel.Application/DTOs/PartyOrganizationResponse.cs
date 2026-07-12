namespace PartyKernel.Application.DTOs;

/// <summary>
      /// PartyOrganization detail response DTO
      /// </summary>
public sealed record PartyOrganizationResponse(
string Id,
Guid PartyId,
string LegalName,
string? TaxId,
DateTime CreatedAt,
DateTime? ModifiedAt
);