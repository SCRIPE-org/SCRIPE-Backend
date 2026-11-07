using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.DTOs.Pipelines;
using FluentValidation;

namespace CRM.Application.DTOs.Pipelines;
/// <summary>
/// Represents ReplacePipelineStageRequestDto in the CRM module.
/// </summary>

public record ReplacePipelineStageRequestDto(
    string ReplacementStageKey
);
