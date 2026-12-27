using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Command to update core parameters of an existing CRM Opportunity.
/// </summary>
public sealed record UpdateOpportunityCommand(
    string OpportunityId,
    string? Title = null,
    decimal? EstimatedAmount = null,
    string? CurrencyCode = null,
    [property: RestrictableFieldAlias("ExpectedCloseDate")] DateTime? TargetCloseDate = null,
    DealKind? DealKind = null,
    string? AccountId = null,
    string? CanonicalContactId = null,
    string ExpectedRowVersion = "",
    string IdempotencyKey = ""
)
    : ICommand<CrmOpportunityDto>,
        IInvalidatesCache,
        IRequireFeature,
        IHasRestrictableFields,
        Core.Application.Idempotency.IIdempotentCommand
{
    public string IdempotencyKey { get; init; } =
        Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
    public string RestrictableResource => "crm.opportunities";
}
