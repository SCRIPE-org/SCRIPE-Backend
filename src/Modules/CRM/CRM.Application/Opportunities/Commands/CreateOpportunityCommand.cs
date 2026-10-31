using Core.Application.Abstractions;
using CRM.Application.Opportunities.DTOs;
using CRM.Domain.Enums;

namespace CRM.Application.Opportunities.Commands;

/// <summary>
/// Command for direct creation of an Opportunity (D2=B).
/// </summary>
public sealed record CreateOpportunityCommand(
    string Title,
    decimal EstimatedAmount,
    string CurrencyCode = "SAR",
    string? TargetStageKey = null,
    DateTime? TargetCloseDate = null,
    DealKind DealKind = DealKind.NewBusiness,
    string? PartyId = null,
    string? AccountId = null,
    string? LeadId = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? DirectCreateSource = null,
    string? DirectCreateRationale = null,
    string IdempotencyKey = ""
) : ICommand<CrmOpportunityDto>, IRequireFeature, IHasRestrictableFields
{
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.opportunities";
}
