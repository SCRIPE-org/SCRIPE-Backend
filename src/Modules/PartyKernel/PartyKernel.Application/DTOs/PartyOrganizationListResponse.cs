namespace PartyKernel.Application.DTOs;

/// <summary>
      /// PartyOrganization list response DTO (used in paginated lists)
      /// </summary>
public sealed record PartyOrganizationListResponse(
string Id,
string LegalName,
string? TaxId
);