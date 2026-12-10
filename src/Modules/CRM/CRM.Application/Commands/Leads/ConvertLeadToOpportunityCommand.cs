using Core.Application.Abstractions;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Leads;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Command to convert a qualified CRM Lead into a CRM Opportunity and optional Account.
/// </summary>
public sealed record ConvertLeadToOpportunityCommand(
    string LeadId,
    string OpportunityTitle,
    decimal EstimatedAmount,
    string? CurrencyCode = null,
    string? TargetStageKey = null,
    DateTime? TargetCloseDate = null,
    DealKind DealKind = DealKind.NewBusiness,
    string? DirectCreateRationale = null,
    string ExpectedRowVersion = "",
    string IdempotencyKey = "",
    bool IsEstimatedAmountProvided = false
)
    : ICommand<ConvertLeadResultDto>,
        IRequireFeature,
        IHasRestrictableFields,
        Core.Application.Idempotency.IIdempotentCommand
{
    public string IdempotencyKey { get; init; } =
        Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.leads";
}
