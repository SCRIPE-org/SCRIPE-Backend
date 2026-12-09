namespace CRM.Application.DTOs.Pipelines;

/// <summary>
/// DTO representing the tenant's default commercial pipeline definition on wire (EP-PIPELINES-GET / EP-PIPELINES-PUT).
/// Exactly 5 canonical active stages; zero stage retirement or additional active identities.
/// </summary>
public record PipelineDefinitionDto(
    string PipelineId,
    string Code,
    string NameEn,
    string? NameAr,
    int Version,
    string RowVersion,
    IReadOnlyList<PipelineStageConfigDto> Stages,
    string? TransitionsJson = null,
    string EntityType = "deal",
    bool IsDefault = true,
    string? PropertiesJson = null,
    string AccessMode = "Standard"
);
