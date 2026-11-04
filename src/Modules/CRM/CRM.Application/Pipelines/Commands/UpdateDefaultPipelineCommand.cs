using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Pipelines.DTOs;

namespace CRM.Application.Pipelines.Commands;

/// <summary>
/// Command for updating the tenant's default commercial pipeline definition and stages (EP-PIPELINES-PUT).
/// </summary>
public record UpdateDefaultPipelineCommand(
    string NameEn,
    string? NameAr,
    IReadOnlyList<UpdatePipelineStageItemDto> Stages,
    string ExpectedRowVersion
) : IRequest<Result<PipelineDefinitionDto>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
