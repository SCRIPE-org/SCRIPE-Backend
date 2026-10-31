using Core.Application.Abstractions;
using CRM.Application.Leads.DTOs;

namespace CRM.Application.Leads.Commands;

/// <summary>
/// Command to link a PartyKernel party (Person and/or Organization) to a CRM Lead.
/// </summary>
public sealed record LinkPartyToLeadCommand(
    string LeadId,
    string? OrganizationPartyId = null,
    string? PersonPartyId = null,
    string? AccountId = null,
    bool CreateMissingParties = true,
    string ExpectedRowVersion = "",
    string IdempotencyKey = ""
) : ICommand<CrmLeadDto>, IRequireFeature, IHasRestrictableFields
{
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.leads";
}
