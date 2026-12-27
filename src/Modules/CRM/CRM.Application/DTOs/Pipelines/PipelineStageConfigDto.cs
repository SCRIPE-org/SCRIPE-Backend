namespace CRM.Application.DTOs.Pipelines;

/// <summary>
/// DTO representing an active pipeline stage configuration on wire (C1-B2).
/// </summary>
public record PipelineStageConfigDto(
    string StageId,
    string StageKey,
    int SortOrder,
    string LabelEn,
    string? LabelAr,
    int? ProbabilityPercent,
    IReadOnlyList<string> RequiredExitFields,
    bool RequiresVerifiedContact,
    string RowVersion,
    string? StatusCategory = null,
    int? SlaTargetDays = null,
    int? CanvasX = null,
    int? CanvasY = null,
    string? PropertiesJson = null,
    bool? TriggerDealConversion = null
);
