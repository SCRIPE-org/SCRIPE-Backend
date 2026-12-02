using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.DTOs.Pipelines;
using FluentValidation;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Represents ReplacePipelineStageCommand in the CRM module.
/// </summary>
public sealed record ReplacePipelineStageCommand(
    string PipelineIdOrCode,
    string StageKeyToRemove,
    string ReplacementStageKey,
    string? IdempotencyKey = null
) : ICommand<PipelineDefinitionDto>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
}
