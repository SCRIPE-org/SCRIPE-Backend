using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.DTOs.Pipelines;
using FluentValidation;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Represents UpdatePipelineCommand in the CRM module.
/// </summary>
public sealed record UpdatePipelineCommand(
    string PipelineIdOrCode,
    string NameEn,
    string? NameAr,
    IReadOnlyList<UpdatePipelineStageItemDto> Stages,
    string? ExpectedRowVersion = "auto",
    string? TransitionsJson = null,
    string? PropertiesJson = null,
    string? IdempotencyKey = null,
    string? EntityType = null,
    bool? IsActive = null,
    string? AccessMode = null
) : ICommand<PipelineDefinitionDto>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
}
