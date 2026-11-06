using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Pipelines.Common;
using CRM.Application.Pipelines.DTOs;
using FluentValidation;

namespace CRM.Application.Pipelines.Commands;

public record CreatePipelineRequestDto(
    string NameEn,
    string? NameAr = null,
    string EntityType = "deal",
    string? Code = null,
    string? CloneFromIdOrCode = null,
    IReadOnlyList<UpdatePipelineStageItemDto>? Stages = null,
    string? TransitionsJson = null,
    string? PropertiesJson = null
);

public record UpdatePipelineByIdRequestDto(
    string NameEn,
    string? NameAr,
    IReadOnlyList<UpdatePipelineStageItemDto> Stages,
    string? ExpectedRowVersion = "auto",
    string? TransitionsJson = null,
    string? PropertiesJson = null,
    string? EntityType = null,
    bool? IsActive = null
);

public record ReplacePipelineStageRequestDto(
    string ReplacementStageKey
);

public record CreatePipelineCommand(
    string NameEn,
    string? NameAr = null,
    string EntityType = "deal",
    string? Code = null,
    string? CloneFromIdOrCode = null,
    IReadOnlyList<UpdatePipelineStageItemDto>? Stages = null,
    string? TransitionsJson = null,
    string? PropertiesJson = null,
    string? IdempotencyKey = null
) : IRequest<Result<PipelineDefinitionDto>>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
}

public sealed class CreatePipelineCommandValidator : AbstractValidator<CreatePipelineCommand>
{
    public CreatePipelineCommandValidator()
    {
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(120);
        RuleFor(x => x.NameAr).MaximumLength(120);
        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}

public record UpdatePipelineCommand(
    string PipelineIdOrCode,
    string NameEn,
    string? NameAr,
    IReadOnlyList<UpdatePipelineStageItemDto> Stages,
    string? ExpectedRowVersion = "auto",
    string? TransitionsJson = null,
    string? PropertiesJson = null,
    string? IdempotencyKey = null,
    string? EntityType = null,
    bool? IsActive = null
) : IRequest<Result<PipelineDefinitionDto>>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
}

public sealed class UpdatePipelineCommandValidator : AbstractValidator<UpdatePipelineCommand>
{
    public UpdatePipelineCommandValidator()
    {
        RuleFor(x => x.PipelineIdOrCode).NotEmpty();
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(120);
        RuleFor(x => x.NameAr).MaximumLength(120);
        RuleFor(x => x.Stages).NotNull().Must(s => s != null && s.Count >= 2)
            .WithErrorCode("CRM_PIPELINE_STAGE_SET_IMMUTABLE")
            .WithMessage("Pipeline must contain at least 2 active stages.");
        RuleForEach(x => x.Stages).ChildRules(stage =>
        {
            stage.RuleFor(s => s.LabelEn).NotEmpty().MaximumLength(120);
            stage.RuleFor(s => s.RequiredExitFields)
                .Must(fields => fields == null || fields.All(PermittedExitFieldKeys.IsPermitted))
                .WithErrorCode("CRM_VALIDATION_FAILED");
        });
        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}

public record ActivatePipelineCommand(
    string PipelineIdOrCode,
    string? IdempotencyKey = null
) : IRequest<Result<PipelineDefinitionDto>>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
}

public sealed class ActivatePipelineCommandValidator : AbstractValidator<ActivatePipelineCommand>
{
    public ActivatePipelineCommandValidator()
    {
        RuleFor(x => x.PipelineIdOrCode).NotEmpty();
        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}

public record DeletePipelineCommand(
    string PipelineIdOrCode,
    string? IdempotencyKey = null
) : IRequest<Result<bool>>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
}

public sealed class DeletePipelineCommandValidator : AbstractValidator<DeletePipelineCommand>
{
    public DeletePipelineCommandValidator()
    {
        RuleFor(x => x.PipelineIdOrCode).NotEmpty();
        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}

public record ReplacePipelineStageCommand(
    string PipelineIdOrCode,
    string StageKeyToRemove,
    string ReplacementStageKey,
    string? IdempotencyKey = null
) : IRequest<Result<PipelineDefinitionDto>>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
}

public sealed class ReplacePipelineStageCommandValidator : AbstractValidator<ReplacePipelineStageCommand>
{
    public ReplacePipelineStageCommandValidator()
    {
        RuleFor(x => x.PipelineIdOrCode).NotEmpty();
        RuleFor(x => x.StageKeyToRemove).NotEmpty();
        RuleFor(x => x.ReplacementStageKey).NotEmpty();
        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
