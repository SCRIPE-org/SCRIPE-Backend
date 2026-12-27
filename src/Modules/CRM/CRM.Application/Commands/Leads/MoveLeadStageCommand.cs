using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Leads;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Command to transition a CRM Lead across dynamic 2..N workflow stages (`SCRIPE-752`).
/// </summary>
public sealed record MoveLeadStageCommand(
    string LeadId,
    string TargetStageKey,
    [property: RestrictableFieldAlias("Notes")] string? Reason = null,
    string? AuditNote = null,
    string? QualificationNotes = null,
    string? DisqualificationReasonCode = null,
    string ExpectedRowVersion = "",
    [property: RestrictableFieldDictionary]
        IReadOnlyDictionary<string, string>? CustomFields = null,
    string? IdempotencyKey = null,
    string? CanonicalContactId = null,
    string? AccountId = null,
    decimal? EstimatedValue = null,
    [property: RestrictableFieldAlias("CurrencyCode")] string? Currency = null,
    [property: RestrictableFieldAlias("Title")] string? ConvertDealTitle = null,
    string? TargetDealPipelineId = null,
    string? TransitionId = null,
    string? ContactId = null,
    string? OwnerUserId = null,
    [property: RestrictableFieldAlias("QualificationNotes")] string? NextStepSummary = null
) : ICommand<CrmLeadDto>, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.leads";
}
