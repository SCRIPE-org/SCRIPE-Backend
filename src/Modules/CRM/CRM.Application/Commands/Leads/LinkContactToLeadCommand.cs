using Core.Application.Abstractions;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Leads;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Command to link a Contacts contact (Person and/or Organization) to a CRM Lead.
/// </summary>
public sealed record LinkContactToLeadCommand(
    string LeadId,
    string? OrganizationContactId = null,
    string? PersonContactId = null,
    string? AccountId = null,
    bool CreateMissingContacts = true,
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
