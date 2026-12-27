using Core.Application.Common;
using CRM.Domain.Entities;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Stage resolution and stage-gate input delegation helpers for <see cref="MoveOpportunityStageCommandHandler"/>.
/// </summary>
public sealed partial class MoveOpportunityStageCommandHandler
{
    private static readonly HashSet<string> ReservedWorkflowEvaluationKeys = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "userRoles",
        "approvedByRoles",
        "visitedStageKeys",
        "hasManagerApproval",
        "allActivitiesCompleted",
        "hasOpenSubtasks",
        "hasActiveQuote",
        "actorUserId",
        "lastTransitionActorUserId",
        "__proto__",
        "constructor",
        "prototype",
    };

    private static CrmPipelineStage? ResolveTargetStage(
        List<CrmPipelineStage> stages,
        string targetStageKey
    )
    {
        if (string.IsNullOrWhiteSpace(targetStageKey))
            return null;

        var trimmed = targetStageKey.Trim();
        var direct = stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, trimmed, StringComparison.OrdinalIgnoreCase)
        );
        if (direct != null)
            return direct;

        if (
            string.Equals(trimmed, "terminal-won", StringComparison.OrdinalIgnoreCase)
            || trimmed.EndsWith(".closed_won", StringComparison.OrdinalIgnoreCase)
        )
        {
            return stages.FirstOrDefault(s =>
                string.Equals(s.StatusCategory, "done", StringComparison.OrdinalIgnoreCase)
                || string.Equals(
                    s.StageKey,
                    "default.closed_won",
                    StringComparison.OrdinalIgnoreCase
                )
            );
        }

        if (
            string.Equals(trimmed, "terminal-lost", StringComparison.OrdinalIgnoreCase)
            || trimmed.EndsWith(".closed_lost", StringComparison.OrdinalIgnoreCase)
        )
        {
            return stages.FirstOrDefault(s =>
                string.Equals(s.StatusCategory, "lost", StringComparison.OrdinalIgnoreCase)
                || string.Equals(
                    s.StageKey,
                    "default.closed_lost",
                    StringComparison.OrdinalIgnoreCase
                )
            );
        }

        return null;
    }

    private Task<Error?> ApplyAndSnapshotStageGateFieldsAsync(
        CrmOpportunity opportunity,
        MoveOpportunityStageCommand request,
        Guid tenantId,
        CancellationToken ct
    ) =>
        OpportunityStageGateInputApplier.ApplyAndSnapshotStageGateFieldsAsync(
            opportunity,
            request,
            tenantId,
            _idEncryption,
            _accountContactRefRepository,
            _personContactRefRepository,
            _contactReadService,
            _tenantUserLookupReader,
            ReservedWorkflowEvaluationKeys,
            ct
        );
}
