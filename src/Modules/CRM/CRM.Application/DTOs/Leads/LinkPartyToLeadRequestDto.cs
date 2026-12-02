using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Leads;

/// <summary>
/// Request payload for linking a PartyKernel Party to a CRM Lead.
/// </summary>
public sealed record LinkPartyToLeadRequestDto(
    string? OrganizationPartyId = null,
    string? PersonPartyId = null,
    string? AccountId = null,
    bool CreateMissingParties = true,
    string ExpectedRowVersion = ""
);
