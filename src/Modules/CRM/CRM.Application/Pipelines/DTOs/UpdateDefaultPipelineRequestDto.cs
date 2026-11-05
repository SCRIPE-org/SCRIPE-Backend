namespace CRM.Application.Pipelines.DTOs;

/// <summary>
/// Wire request payload for updating tenant's default pipeline (EP-PIPELINES-PUT).
/// </summary>
public record UpdateDefaultPipelineRequestDto(
    string NameEn,
    string? NameAr,
    IReadOnlyList<UpdatePipelineStageItemDto> Stages,
    string ExpectedRowVersion,
    bool AllowDynamicStages = true,
    string? TransitionsJson = null
);

