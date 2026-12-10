using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Pipelines;

namespace CRM.Application.Queries.Pipelines;

/// <summary>
/// Query returning the canonical bilingual CRM Deal and Lead pipeline templates from the backend catalog.
/// </summary>
public sealed record GetPipelineTemplatesQuery()
    : IQuery<Result<IReadOnlyList<PipelineDefinitionDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
