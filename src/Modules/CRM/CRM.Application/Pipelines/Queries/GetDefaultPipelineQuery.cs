using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Pipelines.DTOs;

namespace CRM.Application.Pipelines.Queries;

/// <summary>
/// Query retrieving the tenant's default commercial pipeline definition with all 5 active stages.
/// </summary>
public record GetDefaultPipelineQuery : IRequest<Result<PipelineDefinitionDto>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
