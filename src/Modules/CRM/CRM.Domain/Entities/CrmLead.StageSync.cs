using CRM.Domain.Constants;
using CRM.Domain.Enums;

namespace CRM.Domain.Entities;

/// <summary>
/// Stage key and localized snapshot synchronization helpers for <see cref="CrmLead"/>.
/// </summary>
public partial class CrmLead
{
    /// <summary>
    /// Synchronizes <see cref="StageKey"/> and stage label snapshots with the current <see cref="Status"/>
    /// whenever a domain lifecycle transition occurs without an explicit dynamic pipeline stage move.
    /// </summary>
    public void SyncLifecycleStage(
        LeadStatus status,
        string? stageKey = null,
        string? labelEn = null,
        string? labelAr = null,
        Guid? pipelineId = null,
        Guid? stageId = null
    )
    {
        var previousStageKey = StageKey;
        var canonicalKey = string.IsNullOrWhiteSpace(stageKey)
            ? MapCanonicalStageKey(status)
            : stageKey.Trim();

        StageKey = canonicalKey;
        StageLabelEnSnapshot = !string.IsNullOrWhiteSpace(labelEn)
            ? labelEn.Trim()
            : MapCanonicalStageLabelEn(status);
        StageLabelArSnapshot = !string.IsNullOrWhiteSpace(labelAr)
            ? labelAr.Trim()
            : (
                CanonicalStageLocales.TryGetStageLabelAr(canonicalKey, out var resolvedAr)
                    ? resolvedAr
                    : StageLabelEnSnapshot
            );

        if (pipelineId.HasValue && pipelineId.Value != Guid.Empty)
        {
            PipelineId = pipelineId.Value;
        }

        if (stageId.HasValue && stageId.Value != Guid.Empty)
        {
            StageId = stageId.Value;
        }
        else if (!string.Equals(previousStageKey, canonicalKey, StringComparison.OrdinalIgnoreCase))
        {
            // Clear stale StageId when jumping across canonical stages without an explicit pipeline stage ID.
            StageId = null;
        }

        EnteredStageAtUtc = DateTime.UtcNow;
    }

    /// <summary>
    /// Applies explicit pipeline and stage metadata resolved from a tenant's active lead workflow pipeline.
    /// </summary>
    public void ApplyPipelineStageMetadata(
        Guid pipelineId,
        Guid stageId,
        string stageKey,
        string? labelEn,
        string? labelAr
    )
    {
        if (pipelineId != Guid.Empty)
        {
            PipelineId = pipelineId;
        }

        if (stageId != Guid.Empty)
        {
            StageId = stageId;
        }

        if (!string.IsNullOrWhiteSpace(stageKey))
        {
            StageKey = stageKey.Trim();
        }

        if (!string.IsNullOrWhiteSpace(labelEn))
        {
            StageLabelEnSnapshot = labelEn.Trim();
        }

        if (!string.IsNullOrWhiteSpace(labelAr))
        {
            StageLabelArSnapshot = labelAr.Trim();
        }
        else if (
            !string.IsNullOrWhiteSpace(StageKey)
            && CanonicalStageLocales.TryGetStageLabelAr(StageKey, out var resolvedAr)
        )
        {
            StageLabelArSnapshot = resolvedAr;
        }

        EnteredStageAtUtc ??= DateTime.UtcNow;
    }

    private static string MapCanonicalStageKey(LeadStatus status) =>
        status switch
        {
            LeadStatus.New => "lead.new",
            LeadStatus.Working => "lead.working",
            LeadStatus.Qualified => "lead.qualified",
            LeadStatus.Converted => "lead.converted",
            LeadStatus.Disqualified => "lead.disqualified",
            _ => "lead.new",
        };

    private static string MapCanonicalStageLabelEn(LeadStatus status) =>
        status switch
        {
            LeadStatus.New => "New Intake",
            LeadStatus.Working => "Working (In Progress)",
            LeadStatus.Qualified => "Qualified",
            LeadStatus.Converted => "Converted to Deal",
            LeadStatus.Disqualified => "Disqualified",
            _ => "New Intake",
        };
}
