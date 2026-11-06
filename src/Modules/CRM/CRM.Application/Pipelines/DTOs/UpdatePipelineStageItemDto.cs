namespace CRM.Application.Pipelines.DTOs;

/// <summary>
/// DTO representing stage update input for default pipeline administration.
/// </summary>
public record UpdatePipelineStageItemDto(
    string StageKey,
    int SortOrder,
    string LabelEn,
    string? LabelAr,
    int? ProbabilityPercent,
    IReadOnlyList<string>? RequiredExitFields,
    string? StatusCategory = null,
    int? SlaTargetDays = null,
    int? CanvasX = null,
    int? CanvasY = null,
    string? PropertiesJson = null,
    bool? TriggerDealConversion = null
);
