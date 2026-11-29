using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Pipelines;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Command for updating the tenant's default commercial pipeline definition and stages (EP-PIPELINES-PUT).
/// </summary>
public record UpdateDefaultPipelineCommand(
    string NameEn,
    string? NameAr,
    IReadOnlyList<UpdatePipelineStageItemDto> Stages,
    string ExpectedRowVersion,
    string? IdempotencyKey = null,
    bool AllowDynamicStages = false,
    string? TransitionsJson = null
) : ICommand<PipelineDefinitionDto>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
}
