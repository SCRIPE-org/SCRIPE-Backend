using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Pipelines.DTOs;

namespace CRM.Application.Pipelines.Commands;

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
) : IRequest<Result<PipelineDefinitionDto>>, IRequireFeature, IIdempotentCommand{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
}

