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
    string? Reason = null,
    string? AuditNote = null,
    string? QualificationNotes = null,
    string? DisqualificationReasonCode = null,
    string ExpectedRowVersion = "",
    IReadOnlyDictionary<string, string>? CustomFields = null,
    string? IdempotencyKey = null,
    string? PartyId = null,
    string? AccountId = null,
    decimal? EstimatedValue = null,
    string? Currency = null,
    string? ConvertDealTitle = null,
    string? TargetDealPipelineId = null,
    string? TransitionId = null,
    string? ContactId = null,
    string? OwnerUserId = null,
    string? NextStepSummary = null
) : ICommand<CrmLeadDto>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
}
