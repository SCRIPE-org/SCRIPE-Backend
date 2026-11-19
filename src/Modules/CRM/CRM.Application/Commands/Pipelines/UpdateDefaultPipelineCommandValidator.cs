using CRM.Application.Common;
using CRM.Application.DTOs.Pipelines;
using CRM.Domain.Constants;
using CRM.Domain.Enums;
using FluentValidation;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Validator for UpdateDefaultPipelineCommand enforcing C1-B2 invariants:
/// 1. Exactly 5 canonical stage keys with no additions, removals, or duplications.
/// 2. Sort orders forming a contiguous 1..5 permutation.
/// 3. At least one pre-proposal stage ordered prior to default.proposal.
/// 4. Permitted exit fields restricted to allowlist.
/// 5. Valid probability range 0..100.
/// </summary>
public sealed class UpdateDefaultPipelineCommandValidator
    : AbstractValidator<UpdateDefaultPipelineCommand>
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
            .Must(
                (cmd, stages) =>
                    stages != null
                    && (cmd.AllowDynamicStages ? stages.Count >= 2 : stages.Count == 5)
            )
            .WithErrorCode("CRM_PIPELINE_STAGE_SET_IMMUTABLE")
            .WithMessage(cmd =>
                cmd.AllowDynamicStages
                    ? "Pipeline must contain at least 2 active stages."
                    : "Pipeline must contain exactly 5 canonical stages."
            );

        When(
            x => x.Stages != null && x.Stages.Count >= 2,
            () =>
            {
                // Unique non-empty stage keys
                RuleFor(x => x.Stages)
                    .Must(
                        (cmd, stages) =>
                        {
                            if (stages.Any(s => string.IsNullOrWhiteSpace(s.StageKey)))
                                return false;
                            var keys = stages
                                .Select(s => s.StageKey.Trim())
                                .ToHashSet(StringComparer.OrdinalIgnoreCase);
                            if (keys.Count != stages.Count)
                                return false;
                            if (!cmd.AllowDynamicStages)
                            {
                                return (
                                        keys.Count == 5
                                        && DefaultStageKeys.All.All(k => keys.Contains(k))
                                    )
                                    || (
                                        keys.Count == 7
                                        && DefaultStageKeys.CanonicalWithTerminals.All(k =>
                                            keys.Contains(k)
                                        )
                                    );
                            }
                            return true;
                        }
                    )
                    .WithErrorCode("CRM_PIPELINE_STAGE_SET_IMMUTABLE")
                    .WithMessage("Pipeline stage keys must be unique and valid.");

                // Invariant: sortOrder values must form a contiguous 1..N permutation
                RuleFor(x => x.Stages)
                    .Must(stages =>
                    {
                        var orders = stages.Select(s => s.SortOrder).OrderBy(o => o).ToList();
                        return orders.SequenceEqual(Enumerable.Range(1, stages.Count));
                    })
                    .WithErrorCode("CRM_PIPELINE_STAGE_SET_IMMUTABLE")
                    .WithMessage("Stage sort orders must form a contiguous 1..N permutation.");

                // Invariant: If default.proposal is present alongside early canonical stages, at least one early stage must precede default.proposal
                RuleFor(x => x.Stages)
                    .Must(
                        (cmd, stages) =>
                        {
                            var proposal = stages.FirstOrDefault(s =>
                                string.Equals(
                                    s.StageKey,
                                    DefaultStageKeys.Proposal,
                                    StringComparison.OrdinalIgnoreCase
                                )
                            );
                            if (proposal == null)
                            {
                                return cmd.AllowDynamicStages;
                            }
                            var earlyKeys = new[]
                            {
                                DefaultStageKeys.Discovery,
                                DefaultStageKeys.Qualification,
                                DefaultStageKeys.SolutionFit,
                            };
                            var presentEarly = stages
                                .Where(s =>
                                    earlyKeys.Contains(s.StageKey, StringComparer.OrdinalIgnoreCase)
                                )
                                .ToList();
                            if (presentEarly.Count == 0)
                            {
                                return cmd.AllowDynamicStages;
                            }
                            return presentEarly.Any(s => s.SortOrder < proposal.SortOrder);
                        }
                    )
                    .WithErrorCode("CRM_PIPELINE_STAGE_SET_IMMUTABLE")
                    .WithMessage(
                        "At least one pre-proposal stage must retain a sort order prior to the Proposal stage."
                    );

                // Stage-level rules
                RuleForEach(x => x.Stages)
                    .ChildRules(stage =>
                    {
                        stage
                            .RuleFor(s => s.LabelEn)
                            .NotEmpty()
                            .WithMessage("Stage English label is required.")
                            .MaximumLength(120)
                            .WithMessage("Stage English label must not exceed 120 characters.");

                        stage
                            .RuleFor(s => s.LabelAr)
                            .MaximumLength(120)
                            .WithMessage("Stage Arabic label must not exceed 120 characters.");

                        stage
                            .RuleFor(s => s.ProbabilityPercent)
                            .InclusiveBetween(0, 100)
                            .When(s => s.ProbabilityPercent.HasValue)
                            .WithErrorCode("CRM_VALIDATION_FAILED")
                            .WithMessage("Probability percent must be between 0 and 100.");

                        stage
                            .RuleFor(s => s.RequiredExitFields)
                            .Must(fields =>
                                fields == null || fields.All(PermittedExitFieldKeys.IsPermitted)
                            )
                            .WithErrorCode("CRM_VALIDATION_FAILED")
                            .WithMessage(
                                "Required exit fields contains invalid or unpermitted field keys."
                            );
                    });
            }
        );
    }
}
