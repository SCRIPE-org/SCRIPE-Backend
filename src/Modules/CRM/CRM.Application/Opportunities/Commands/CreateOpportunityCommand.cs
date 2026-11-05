using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Opportunities.DTOs;
using CRM.Domain.Enums;
using Core.Application.Idempotency;

namespace CRM.Application.Opportunities.Commands;

/// <summary>
/// Command to create a new commercial opportunity.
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
) : IRequest<Result<CrmOpportunityDto>>, IRequireFeature, IHasRestrictableFields, Core.Application.Idempotency.IIdempotentCommand{
    public string IdempotencyKey { get; init; } = Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.opportunities";
}
