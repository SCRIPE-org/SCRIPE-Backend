using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Domain.Entities;

/// <summary>
/// Domain lifecycle state transitions and qualification behaviors for <see cref="CrmLead"/>.
/// </summary>
public partial class CrmLead
    : AuditableEntity<Guid>,
        ITenantAwareEntity,
        ICrmScopedRecord,
        IConcurrencyAwareEntity
{
    /// <summary>
    /// Advances the concurrency token when mutating lead state.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Indicates whether the lead has reached a terminal state (Converted or Disqualified).
    /// </summary>
    public bool IsTerminal => Status is LeadStatus.Converted or LeadStatus.Disqualified;

    /// <summary>
    /// Qualifies the lead and records qualification decision and actor metadata.
    /// </summary>
    public void Qualify(Guid? qualifiedByUserId = null, string? notes = null)
    {
        if (Status == LeadStatus.Converted)
        {
            throw new InvalidOperationException($"Cannot qualify lead in terminal state {Status}.");
        }
        Status = LeadStatus.Qualified;
        QualificationDecision = Enums.QualificationDecision.Qualified;
        QualifiedAtUtc = DateTime.UtcNow;
        QualifiedByUserId = qualifiedByUserId;
        if (notes != null)
        {
            QualificationNotes = notes;
        }
        DisqualificationReason = null;
        DisqualificationReasonCode = null;
        DisqualifiedAtUtc = null;
        AdvanceRowVersion();
    }

    /// <summary>
    /// Disqualifies the lead with a required reason and optional categorical code.
    /// </summary>
    public void Disqualify(string reason, string? reasonCode = null)
    {
        if (IsTerminal)
        {
            throw new InvalidOperationException(
                $"Cannot disqualify lead in terminal state {Status}."
            );
        }
        Status = LeadStatus.Disqualified;
        QualificationDecision = Enums.QualificationDecision.Disqualified;
        DisqualificationReason = reason;
        DisqualificationReasonCode = reasonCode;
        DisqualifiedAtUtc = DateTime.UtcNow;
        AdvanceRowVersion();
    }

    /// <summary>
    /// Links an organization and/or person party from PartyKernel to the lead.
    /// </summary>
    public void LinkParty(Guid? organizationPartyId, Guid? personPartyId, Guid? accountId = null)
    {
        if (IsTerminal)
        {
            throw new InvalidOperationException(
                $"Cannot link party to lead in terminal state {Status}."
            );
        }
        OrganizationPartyId = organizationPartyId;
        PersonPartyId = personPartyId;
        if (accountId.HasValue)
        {
            AccountId = accountId;
        }
        VerifiedPartyId = organizationPartyId ?? personPartyId ?? VerifiedPartyId;
        AdvanceRowVersion();
    }

    /// <summary>
    /// Marks the lead as converted into a commercial opportunity, account, and contact.
    /// </summary>
    public void Convert(Guid opportunityId, Guid? accountId = null, Guid? contactId = null)
    {
        if (IsTerminal)
        {
            throw new InvalidOperationException($"Cannot convert lead in terminal state {Status}.");
        }
        Status = LeadStatus.Converted;
        ConvertedOpportunityId = opportunityId;
        if (accountId.HasValue)
        {
            ConvertedAccountId = accountId;
        }
        if (contactId.HasValue)
        {
            ConvertedContactId = contactId;
        }
        ConvertedAtUtc = DateTime.UtcNow;
        AdvanceRowVersion();
    }

    /// <summary>
    /// Reverts a previously converted lead back to an active or disqualified status.
    /// </summary>
    public void RevertConversion(
        LeadStatus targetStatus,
        Guid? actorUserId = null,
        string? notes = null,
        string? disqualificationReason = null,
        string? disqualificationReasonCode = null
    )
    {
        if (Status != LeadStatus.Converted)
        {
            throw new InvalidOperationException(
                $"Cannot revert conversion on lead in state {Status}."
            );
        }

        ConvertedOpportunityId = null;
        ConvertedAtUtc = null;

        if (targetStatus == LeadStatus.Qualified)
        {
            Status = LeadStatus.Qualified;
            QualificationDecision = Enums.QualificationDecision.Qualified;
            QualifiedAtUtc ??= DateTime.UtcNow;
            if (actorUserId.HasValue)
            {
                QualifiedByUserId = actorUserId;
            }
            if (!string.IsNullOrWhiteSpace(notes))
            {
                QualificationNotes = notes;
            }
            DisqualificationReason = null;
            DisqualificationReasonCode = null;
            DisqualifiedAtUtc = null;
        }
        else if (targetStatus == LeadStatus.Working)
        {
            Status = LeadStatus.Working;
            QualificationDecision = null;
            QualifiedAtUtc = null;
            QualifiedByUserId = null;
            DisqualificationReason = null;
            DisqualificationReasonCode = null;
            DisqualifiedAtUtc = null;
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
        }
        else if (targetStatus == LeadStatus.Disqualified)
        {
            Status = LeadStatus.Disqualified;
            QualificationDecision = Enums.QualificationDecision.Disqualified;
            DisqualificationReason =
                disqualificationReason ?? disqualificationReasonCode ?? "Reverted and disqualified";
            DisqualificationReasonCode = disqualificationReasonCode;
            DisqualifiedAtUtc = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(notes))
            {
                QualificationNotes = notes;
            }
        }

        AdvanceRowVersion();
    }

    /// <summary>
    /// Transitions the lead to Working status and clears prior qualification decisions if applicable.
    /// </summary>
    public void MarkWorking()
    {
        if (Status is LeadStatus.New or LeadStatus.Qualified or LeadStatus.Disqualified)
        {
            Status = LeadStatus.Working;
            if (QualificationDecision.HasValue)
            {
                QualificationDecision = null;
                QualifiedAtUtc = null;
                QualifiedByUserId = null;
                DisqualificationReason = null;
                DisqualificationReasonCode = null;
                DisqualifiedAtUtc = null;
            }
            AdvanceRowVersion();
        }
    }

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
