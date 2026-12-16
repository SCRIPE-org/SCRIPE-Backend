using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Common;

/// <summary>
/// Synchronizes <see cref="CrmLead"/> pipeline and stage metadata after lifecycle mutations
/// when a lead workflow pipeline is active for the tenant.
/// </summary>
internal static class CrmLeadPipelineStageSyncHelper
{
    /// <summary>
    /// Resolves the tenant's lead workflow pipeline (when available) and enriches the lead's
    /// <see cref="CrmLead.PipelineId"/>, <see cref="CrmLead.StageId"/>, <see cref="CrmLead.StageKey"/>,
    /// and localized stage label snapshots for its current <see cref="CrmLead.Status"/>.
    /// </summary>
    public static async Task TrySynchronizeFromPipelineAsync(
        CrmLead lead,
        ICrmPipelineRepository? pipelineRepository,
        CancellationToken ct
    )
    {
        if (pipelineRepository is null)
        {
            return;
        }

        CrmPipeline? leadPipeline = null;
        if (lead.PipelineId.HasValue && lead.PipelineId.Value != Guid.Empty)
        {
            var candidate = await pipelineRepository.GetByIdWithStagesAsync(
                lead.PipelineId.Value,
                ct
            );
            if (
                candidate is not null
                && string.Equals(candidate.EntityType, "lead", StringComparison.OrdinalIgnoreCase)
            )
            {
                leadPipeline = candidate;
            }
        }

        leadPipeline ??= await pipelineRepository.GetActivePipelineAsync("lead", ct);
        if (
            leadPipeline is null
            || !string.Equals(leadPipeline.EntityType, "lead", StringComparison.OrdinalIgnoreCase)
            || leadPipeline.Stages.Count == 0
        )
        {
            return;
        }

        var canonicalStageKey = CrmWorkflowTransitionGuard.MapLeadStatusToCanonicalStageKey(
            lead.Status
        );
        var matchedStage =
            leadPipeline.Stages.FirstOrDefault(s =>
                string.Equals(s.StageKey, canonicalStageKey, StringComparison.OrdinalIgnoreCase)
            ) ?? ResolveFallbackStageByStatus(leadPipeline.Stages, lead.Status);

        if (matchedStage is not null)
        {
            lead.ApplyPipelineStageMetadata(
                leadPipeline.Id,
                matchedStage.Id,
                matchedStage.StageKey,
                matchedStage.LabelEn,
                matchedStage.LabelAr
            );
        }
    }

    private static CrmPipelineStage? ResolveFallbackStageByStatus(
        IEnumerable<CrmPipelineStage> stages,
        LeadStatus status
    )
    {
        var ordered = stages.OrderBy(s => s.SortOrder).ToList();
        return status switch
        {
            LeadStatus.New => ordered.FirstOrDefault(s =>
                string.Equals(s.StatusCategory, "todo", StringComparison.OrdinalIgnoreCase)
                || s.StageKey.EndsWith(".new", StringComparison.OrdinalIgnoreCase)
            ),
            LeadStatus.Working => ordered.FirstOrDefault(s =>
                string.Equals(s.StatusCategory, "in_progress", StringComparison.OrdinalIgnoreCase)
                && !s.StageKey.Contains("qualif", StringComparison.OrdinalIgnoreCase)
            ),
            LeadStatus.Qualified => ordered.FirstOrDefault(s =>
                s.StageKey.Contains("qualif", StringComparison.OrdinalIgnoreCase)
                || (
                    string.Equals(s.StatusCategory, "done", StringComparison.OrdinalIgnoreCase)
                    && !s.TriggerDealConversion
                )
            ),
            LeadStatus.Converted => ordered.FirstOrDefault(s =>
                s.TriggerDealConversion
                || string.Equals(s.StatusCategory, "done", StringComparison.OrdinalIgnoreCase)
            ),
            LeadStatus.Disqualified => ordered.FirstOrDefault(s =>
                string.Equals(s.StatusCategory, "lost", StringComparison.OrdinalIgnoreCase)
            ),
            _ => null,
        };
    }
}
