using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.DTOs.Pipelines;
using FluentValidation;

namespace CRM.Application.DTOs.Pipelines;

/// <summary>
/// Represents UpdatePipelineByIdRequestDto in the CRM module.
/// </summary>
public record UpdatePipelineByIdRequestDto(
    string NameEn,
    string? NameAr,
    IReadOnlyList<UpdatePipelineStageItemDto> Stages,
    string? ExpectedRowVersion = "auto",
    string? TransitionsJson = null,
    string? PropertiesJson = null,
    string? EntityType = null,
    bool? IsActive = null,
    string? AccessMode = null
);
