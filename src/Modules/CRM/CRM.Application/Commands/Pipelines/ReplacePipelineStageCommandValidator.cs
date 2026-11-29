using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.DTOs.Pipelines;
using FluentValidation;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Represents ReplacePipelineStageCommandValidator in the CRM module.
/// </summary>
public sealed class ReplacePipelineStageCommandValidator
    : AbstractValidator<ReplacePipelineStageCommand>
{
    public ReplacePipelineStageCommandValidator()
    {
        RuleFor(x => x.PipelineIdOrCode).NotEmpty();
        RuleFor(x => x.StageKeyToRemove).NotEmpty();
        RuleFor(x => x.ReplacementStageKey).NotEmpty();
        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
