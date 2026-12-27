using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Leads;

/// <summary>
/// Request payload for linking a Contacts Contact to a CRM Lead.
/// </summary>
public sealed record LinkContactToLeadRequestDto(
    string? OrganizationContactId = null,
    string? PersonContactId = null,
    string? AccountId = null,
    bool CreateMissingContacts = true,
    string ExpectedRowVersion = ""
);
