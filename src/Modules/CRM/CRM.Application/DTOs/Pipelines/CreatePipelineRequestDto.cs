using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.DTOs.Pipelines;
using FluentValidation;

namespace CRM.Application.DTOs.Pipelines;

/// <summary>
/// Represents CreatePipelineRequestDto in the CRM module.
/// </summary>
public record CreatePipelineRequestDto(
    string NameEn,
    string? NameAr = null,
    string EntityType = "deal",
    string? Code = null,
    string? CloneFromIdOrCode = null,
    IReadOnlyList<UpdatePipelineStageItemDto>? Stages = null,
    string? TransitionsJson = null,
    string? PropertiesJson = null,
    string? AccessMode = null
);
