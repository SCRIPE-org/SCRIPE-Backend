using AstraFlow.Security;
using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Opportunities;

/// <summary>
/// Data transfer object for CRM Opportunity records with encrypted wire IDs and Base64 RowVersion.
/// </summary>
public sealed record CrmOpportunityDto(
    string Id,
    string Title,
    string? LeadId,
    string? AccountId,
    string? CanonicalContactId,
    string PipelineId,
    string StageId,
    string StageKey,
    string StageLabelEnSnapshot,
    string? StageLabelArSnapshot,
    int PipelineVersionSnapshot,
    string? LastActiveStageKey,
    string? OwnerUserId,
    string? OwnerTeamId,
    DealKind DealKind,
    HqOutcomeKind? HqOutcomeKind,
    string? TargetExistingTenantId,
    decimal? EstimatedAmount,
    string CurrencyCode,
    DateTime? TargetCloseDate,
    OpportunityStatus Status,
    string StatusName,
    string? LossReasonCode,
    string? CompetitorName,
    [property: AstraSensitive] string? CloseNotes,
    [property: AstraSensitive] string? ApprovalEvidenceRef,
    DateTime? ClosedAtUtc,
    string? ClosedByUserId,
    string? DirectCreateSource,
    string? DirectCreateRationale,
    string? ExitChecklistJson,
    DateTime CreatedAt,
    string RowVersion,
    IReadOnlyList<string> MaskedFieldKeys,
    bool IsReplay = false,
    string? PrimaryContactRole = null,
    bool SolutionFitConfirmed = false,
    string? CanonicalContactDisplayName = null,
    string? AccountDisplayName = null,
    string? PrimaryContactName = null,
    string? OwnerDisplayName = null,
    DateTime? EnteredStageAtUtc = null,
    decimal? DiscountPercent = null,
    string? NextStepSummary = null
);
