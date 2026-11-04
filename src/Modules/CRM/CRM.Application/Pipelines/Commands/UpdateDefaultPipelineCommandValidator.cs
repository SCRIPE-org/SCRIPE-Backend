using FluentValidation;
using CRM.Application.Pipelines.Common;
using CRM.Application.Pipelines.DTOs;
using CRM.Domain.Enums;

namespace CRM.Application.Pipelines.Commands;

/// <summary>
/// Validator for UpdateDefaultPipelineCommand enforcing C1-B2 invariants:
/// 1. Exactly 5 canonical stage keys with no additions, removals, or duplications.
/// 2. Sort orders forming a contiguous 1..5 permutation.
/// 3. At least one pre-proposal stage ordered prior to default.proposal.
/// 4. Permitted exit fields restricted to allowlist.
/// 5. Valid probability range 0..100.
/// </summary>
public sealed class UpdateDefaultPipelineCommandValidator : AbstractValidator<UpdateDefaultPipelineCommand>
{
    public UpdateDefaultPipelineCommandValidator()
    {
        RuleFor(x => x.NameEn)
            .NotEmpty()
            .WithMessage("Pipeline English name is required.")
            .MaximumLength(120)
            .WithMessage("Pipeline English name must not exceed 120 characters.");

        RuleFor(x => x.NameAr)
            .MaximumLength(120)
            .WithMessage("Pipeline Arabic name must not exceed 120 characters.");

        RuleFor(x => x.ExpectedRowVersion)
            .NotEmpty()
            .WithMessage("Expected row version is required for concurrency control.");

        RuleFor(x => x.IdempotencyKey)
            .MaximumLength(255)
            .WithMessage("IdempotencyKey cannot exceed 255 characters.")
            .When(x => !string.IsNullOrEmpty(x.IdempotencyKey));

        RuleFor(x => x.Stages)
            .NotNull()
            .WithMessage("Stages collection is required.")
            .Must(stages => stages != null && stages.Count == 5)
            .WithErrorCode("CRM_PIPELINE_STAGE_SET_IMMUTABLE")
            .WithMessage("Pipeline must contain exactly 5 canonical stages.");

        When(x => x.Stages != null && x.Stages.Count == 5, () =>
        {
            // Invariant: Must contain all 5 and only the 5 canonical active StageKeys
            RuleFor(x => x.Stages)
                .Must(stages =>
                {
                    var keys = stages.Select(s => s.StageKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    return keys.Count == 5 && DefaultStageKeys.All.All(k => keys.Contains(k));
                })
                .WithErrorCode("CRM_PIPELINE_STAGE_SET_IMMUTABLE")
                .WithMessage("Pipeline must contain all 5 canonical active stage keys exactly once.");

            // Invariant: sortOrder values must form a contiguous 1..5 permutation
            RuleFor(x => x.Stages)
                .Must(stages =>
                {
                    var orders = stages.Select(s => s.SortOrder).OrderBy(o => o).ToList();
                    return orders.SequenceEqual(new[] { 1, 2, 3, 4, 5 });
                })
                .WithErrorCode("CRM_PIPELINE_STAGE_SET_IMMUTABLE")
                .WithMessage("Stage sort orders must form a contiguous 1..5 permutation.");

            // Invariant: At least one early stage must precede default.proposal
            RuleFor(x => x.Stages)
                .Must(stages =>
                {
                    var proposal = stages.FirstOrDefault(s => string.Equals(s.StageKey, DefaultStageKeys.Proposal, StringComparison.OrdinalIgnoreCase));
                    if (proposal == null) return false;
                    var earlyKeys = new[] { DefaultStageKeys.Discovery, DefaultStageKeys.Qualification, DefaultStageKeys.SolutionFit };
                    return stages.Any(s => earlyKeys.Contains(s.StageKey, StringComparer.OrdinalIgnoreCase) && s.SortOrder < proposal.SortOrder);
                })
                .WithErrorCode("CRM_PIPELINE_STAGE_SET_IMMUTABLE")
                .WithMessage("At least one pre-proposal stage must retain a sort order prior to the Proposal stage.");

            // Stage-level rules
            RuleForEach(x => x.Stages).ChildRules(stage =>
            {
                stage.RuleFor(s => s.LabelEn)
                    .NotEmpty()
                    .WithMessage("Stage English label is required.")
                    .MaximumLength(120)
                    .WithMessage("Stage English label must not exceed 120 characters.");

                stage.RuleFor(s => s.LabelAr)
                    .MaximumLength(120)
                    .WithMessage("Stage Arabic label must not exceed 120 characters.");

                stage.RuleFor(s => s.ProbabilityPercent)
                    .InclusiveBetween(0, 100)
                    .When(s => s.ProbabilityPercent.HasValue)
                    .WithErrorCode("CRM_VALIDATION_FAILED")
                    .WithMessage("Probability percent must be between 0 and 100.");

                stage.RuleFor(s => s.RequiredExitFields)
                    .Must(fields => fields == null || fields.All(PermittedExitFieldKeys.IsPermitted))
                    .WithErrorCode("CRM_VALIDATION_FAILED")
                    .WithMessage("Required exit fields contains invalid or unpermitted field keys.");
            });
        });
    }
}
