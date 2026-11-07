using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Pipelines;

namespace CRM.Application.Queries.Pipelines;

/// <summary>
/// Query retrieving the tenant's default commercial pipeline definition with all 5 active stages.
/// </summary>
public record GetDefaultPipelineQuery : IQuery<Result<PipelineDefinitionDto>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
