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
    IReadOnlyList<string>? RequiredExitFields
);
