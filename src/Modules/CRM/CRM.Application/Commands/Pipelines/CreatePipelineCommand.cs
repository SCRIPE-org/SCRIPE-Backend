using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.DTOs.Pipelines;
using FluentValidation;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Represents CreatePipelineCommand in the CRM module.
/// </summary>
public sealed record CreatePipelineCommand(
    string NameEn,
    string? NameAr = null,
    string EntityType = "deal",
    string? Code = null,
    string? CloneFromIdOrCode = null,
    IReadOnlyList<UpdatePipelineStageItemDto>? Stages = null,
    string? TransitionsJson = null,
    string? PropertiesJson = null,
    string? IdempotencyKey = null,
    string? AccessMode = null
) : ICommand<PipelineDefinitionDto>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
}
