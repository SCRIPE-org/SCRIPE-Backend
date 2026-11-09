using Core.Application.Abstractions;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Opportunities;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Command to reopen a previously closed Opportunity (PD-3 deterministic restoration).
/// </summary>
public sealed record ReopenOpportunityCommand(
    string OpportunityId,
    string Reason,
    string ExpectedRowVersion = "",
    string IdempotencyKey = ""
)
    : ICommand<CrmOpportunityDto>,
        IRequireFeature,
        IHasRestrictableFields,
        Core.Application.Idempotency.IIdempotentCommand
{
    public string IdempotencyKey { get; init; } =
        Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.opportunities";
}
