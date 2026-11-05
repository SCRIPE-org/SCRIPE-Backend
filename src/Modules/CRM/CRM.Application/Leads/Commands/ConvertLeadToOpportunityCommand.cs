using Core.Application.Abstractions;
using CRM.Application.Leads.DTOs;
using CRM.Domain.Enums;
using Core.Application.Idempotency;

namespace CRM.Application.Leads.Commands;

/// <summary>
/// Command to convert a qualified CRM Lead into a CRM Opportunity and optional Account.
/// </summary>
public sealed record ConvertLeadToOpportunityCommand(
    string LeadId,
    string OpportunityTitle,
    decimal EstimatedAmount,
    string CurrencyCode = "SAR",
    string? TargetStageKey = null,
    DateTime? TargetCloseDate = null,
    DealKind DealKind = DealKind.NewBusiness,
    string? DirectCreateRationale = null,
    string ExpectedRowVersion = "",
    string IdempotencyKey = ""
) : ICommand<ConvertLeadResultDto>, IRequireFeature, IHasRestrictableFields, Core.Application.Idempotency.IIdempotentCommand{
    public string IdempotencyKey { get; init; } = Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.leads";
}
