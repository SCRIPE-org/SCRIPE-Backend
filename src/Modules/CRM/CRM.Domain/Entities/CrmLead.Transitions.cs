using Core.Domain.Primitives;
using CRM.Domain.Enums;

namespace CRM.Domain.Entities;

/// <summary>
/// Workflow stage movement and stage transitions for <see cref="CrmLead"/>.
/// </summary>
public partial class CrmLead : AggregateRoot<Guid>
{
    /// <summary>
    /// Transitions a non-converted lead to the requested active status.
    /// </summary>
    public void TransitionStage(LeadStatus targetStatus)
    {
        if (Status == LeadStatus.Converted)
        {
            throw new InvalidOperationException(
                "Cannot transition a lead that has already been converted."
            );
        }

        if (targetStatus == LeadStatus.Working)
        {
            MarkWorking();
        }
        else if (targetStatus == LeadStatus.New)
        {
            Status = LeadStatus.New;
            QualificationDecision = null;
            QualifiedAtUtc = null;
            QualifiedByUserId = null;
            DisqualificationReason = null;
            DisqualificationReasonCode = null;
            DisqualifiedAtUtc = null;
            SyncLifecycleStage(LeadStatus.New);
            AdvanceRowVersion();
        }
        else if (targetStatus == LeadStatus.Qualified)
        {
            Status = LeadStatus.Qualified;
            QualificationDecision = Enums.QualificationDecision.Qualified;
            QualifiedAtUtc ??= DateTime.UtcNow;
            DisqualificationReason = null;
            DisqualificationReasonCode = null;
            DisqualifiedAtUtc = null;
            SyncLifecycleStage(LeadStatus.Qualified);
            AdvanceRowVersion();
        }
    }

    /// <summary>
    /// Marks the lead as contacted by transitioning to Working status.
    /// </summary>
    public void MarkContacted() => MarkWorking();

    /// <summary>
    /// Assigns an owner user and optional departmental team to the lead.
    /// </summary>
    public void AssignOwner(Guid ownerUserId, Guid? ownerTeamId)
    {
        OwnerUserId = ownerUserId;
        OwnerTeamId = ownerTeamId;
        AdvanceRowVersion();
    }

    /// <summary>
    /// Moves the lead into a dynamic 2..N workflow stage and synchronizes <see cref="Status"/> from the stage's category (`SCRIPE-752`).
    /// </summary>
    public void MoveWorkflowStage(
        string stageKey,
        string statusCategory,
        string? labelEn = null,
        string? labelAr = null,
        Guid? pipelineId = null,
        Guid? stageId = null,
        bool triggersDealConversion = false
    )
    {
        StageKey = stageKey.Trim();
        StageLabelEnSnapshot = labelEn ?? stageKey;
        StageLabelArSnapshot = labelAr ?? labelEn ?? stageKey;
        PipelineId = pipelineId ?? PipelineId;
        StageId = stageId ?? StageId;
        EnteredStageAtUtc = DateTime.UtcNow;

        var normCategory = (statusCategory ?? "in_progress").Trim().ToLowerInvariant();
        if (normCategory == "todo" || stageKey.EndsWith(".new", StringComparison.OrdinalIgnoreCase))
        {
            Status = LeadStatus.New;
            DisqualifiedAtUtc = null;
            DisqualificationReason = null;
            DisqualificationReasonCode = null;
            QualificationDecision = null;
        }
        else if (
            normCategory == "lost"
            || stageKey.EndsWith(".disqualified", StringComparison.OrdinalIgnoreCase)
        )
        {
            Status = LeadStatus.Disqualified;
            QualificationDecision = Enums.QualificationDecision.Disqualified;
            DisqualifiedAtUtc ??= DateTime.UtcNow;
        }
        else if (normCategory == "done")
        {
            DisqualifiedAtUtc = null;
            DisqualificationReason = null;
            DisqualificationReasonCode = null;

            if (triggersDealConversion || ConvertedOpportunityId.HasValue)
            {
                Status = LeadStatus.Converted;
                ConvertedAtUtc ??= DateTime.UtcNow;
            }
            else
            {
                Status = LeadStatus.Qualified;
                QualificationDecision = Enums.QualificationDecision.Qualified;
                QualifiedAtUtc ??= DateTime.UtcNow;
            }
        }
        else
        {
            DisqualifiedAtUtc = null;
            DisqualificationReason = null;
            DisqualificationReasonCode = null;

            if (stageKey.Contains("qualif", StringComparison.OrdinalIgnoreCase))
            {
                Status = LeadStatus.Qualified;
                QualificationDecision = Enums.QualificationDecision.Qualified;
                QualifiedAtUtc ??= DateTime.UtcNow;
            }
            else
            {
                Status = LeadStatus.Working;
                QualificationDecision = null;
            }
        }

        AdvanceRowVersion();
    }
}
