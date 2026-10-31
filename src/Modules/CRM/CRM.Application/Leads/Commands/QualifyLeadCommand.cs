using Core.Application.Abstractions;
using CRM.Application.Leads.DTOs;
using CRM.Domain.Enums;

namespace CRM.Application.Leads.Commands;

/// <summary>
/// Command to qualify or disqualify a CRM Lead.
/// </summary>
public sealed record QualifyLeadCommand(
    string LeadId,
    QualificationDecision Decision,
    string? DisqualificationReasonCode = null,
    string? DisqualificationReason = null,
    string? QualificationNotes = null,
    string ExpectedRowVersion = "",
    string IdempotencyKey = ""
) : ICommand<CrmLeadDto>, IRequireFeature, IHasRestrictableFields
{
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.leads";
}
