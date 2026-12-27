using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Command to create a new commercial opportunity.
/// </summary>
public sealed record CreateOpportunityCommand(
    string Title,
    decimal EstimatedAmount,
    string? CurrencyCode = null,
    string? TargetStageKey = null,
    [property: RestrictableFieldAlias("ExpectedCloseDate")] DateTime? TargetCloseDate = null,
    DealKind DealKind = DealKind.NewBusiness,
    string? CanonicalContactId = null,
    string? AccountId = null,
    string? LeadId = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? DirectCreateSource = null,
    [property: RestrictableFieldAlias("Rationale")] string? DirectCreateRationale = null,
    string IdempotencyKey = "",
    string? PipelineId = null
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
