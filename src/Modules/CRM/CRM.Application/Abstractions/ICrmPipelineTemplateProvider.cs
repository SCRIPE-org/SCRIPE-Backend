using CRM.Application.DTOs.Pipelines;

namespace CRM.Application.Abstractions;

/// <summary>
/// Read-only provider exposing the canonical bilingual CRM Deal &amp; Lead pipeline templates
/// so Workflow Studio consumes the exact server-side seed catalog without hardcoded frontend drift.
/// </summary>
public interface ICrmPipelineTemplateProvider
{
    IReadOnlyList<PipelineDefinitionDto> GetTemplates();
}
