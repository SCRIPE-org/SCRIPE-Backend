using Core.Application.Abstractions;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Leads;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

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
)
    : ICommand<CrmLeadDto>,
        IRequireFeature,
        IHasRestrictableFields,
        Core.Application.Idempotency.IIdempotentCommand
{
    public string IdempotencyKey { get; init; } =
        Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.leads";
}
