using Core.Application.Abstractions;
using CRM.Application.Opportunities.DTOs;
using CRM.Domain.Enums;
using Core.Application.Idempotency;

namespace CRM.Application.Opportunities.Commands;

/// <summary>
/// Command to update core parameters of an existing CRM Opportunity.
/// </summary>
public sealed record UpdateOpportunityCommand(
    string OpportunityId,
    string Title,
    decimal EstimatedAmount,
    string CurrencyCode = "SAR",
    DateTime? TargetCloseDate = null,
    DealKind DealKind = DealKind.NewBusiness,
    string? AccountId = null,
    string? PartyId = null,
    string ExpectedRowVersion = "",
    string IdempotencyKey = ""
) : ICommand<CrmOpportunityDto>, IRequireFeature, IHasRestrictableFields, Core.Application.Idempotency.IIdempotentCommand{
    public string IdempotencyKey { get; init; } = Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.opportunities";
}
