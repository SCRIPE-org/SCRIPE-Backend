using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Common;
using CRM.Application.DTOs.Pipelines;
using FluentValidation;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Represents UpdatePipelineCommandValidator in the CRM module.
/// </summary>
public sealed class UpdatePipelineCommandValidator : AbstractValidator<UpdatePipelineCommand>
{
    public UpdatePipelineCommandValidator()
    {
        RuleFor(x => x.PipelineIdOrCode).NotEmpty();
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(120);
        RuleFor(x => x.NameAr).MaximumLength(120);
        RuleFor(x => x.Stages)
            .NotNull()
            .Must(s => s != null && s.Count >= 2)
            .WithErrorCode("CRM_PIPELINE_STAGE_SET_IMMUTABLE")
            .WithMessage("Pipeline must contain at least 2 active stages.");
        RuleForEach(x => x.Stages)
            .ChildRules(stage =>
            {
                stage.RuleFor(s => s.LabelEn).NotEmpty().MaximumLength(120);
                stage
                    .RuleFor(s => s.RequiredExitFields)
                    .Must(fields =>
                        fields == null || fields.All(PermittedExitFieldKeys.IsPermitted)
                    )
                    .WithErrorCode("CRM_VALIDATION_FAILED");
            });
        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
