using AstraFlow.Mediator;
using Core.Application.Abstractions;
using CRM.Application.Leads.DTOs;

namespace CRM.Application.Leads.Commands;

/// <summary>
/// Command to assign an owner user or team to a CRM Lead with optimistic concurrency and D4 RLS.
/// </summary>
public sealed record AssignLeadOwnerCommand(
    string LeadId,
    string OwnerUserId,
    string? OwnerTeamId = null,
    string? AssignmentReason = null,
    string ExpectedRowVersion = ""
) : ICommand<CrmLeadDto>, IRequireFeature, IHasRestrictableFields
{
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.leads";
}
