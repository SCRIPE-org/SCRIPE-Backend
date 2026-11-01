using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CRM.Domain.Common;
using CRM.Domain.Enums;

namespace CRM.Domain.Entities;

/// <summary>
/// CRM Opportunity aggregate root representing a qualified deal moving through the sales pipeline.
/// Governed by D4/B row-level security (Owner, Team, and Manager grants).
/// </summary>
public class CrmOpportunity : AuditableEntity<Guid>, ITenantAwareEntity, ICrmScopedRecord, IConcurrencyAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Commercial deal title (max 240 chars).
    /// </summary>
    public string Title { get; set; } = null!;

    /// <summary>
    /// Optional originating Lead ID if converted from a lead.
    /// </summary>
    public Guid? LeadId { get; set; }

    /// <summary>
    /// Optional linked Account ID (CrmAccountPartyRef).
    /// </summary>
    public Guid? AccountId { get; set; }

    /// <summary>
    /// Optional at creation (PD-1), but strictly required before Proposal stage, Won closure,
    /// or customer-bound HQ fulfillment.
    /// </summary>
    public Guid? PartyId { get; set; }

    public Guid PipelineId { get; set; }
    public Guid StageId { get; set; }
    public string StageKey { get; set; } = null!;
    public string StageLabelEnSnapshot { get; set; } = null!;
    public string? StageLabelArSnapshot { get; set; }
    public int PipelineVersionSnapshot { get; set; } = 1;

    /// <summary>
    /// Last active stage key prior to terminal closure (used for deterministic reopen per PD-3).
    /// </summary>
    public string? LastActiveStageKey { get; set; }

    public Guid? OwnerUserId { get; set; }
    public Guid? OwnerTeamId { get; set; }

    public DealKind DealKind { get; set; } = DealKind.NewBusiness;
    public HqOutcomeKind? HqOutcomeKind { get; set; }
    public Guid? TargetExistingTenantId { get; set; }

    public decimal EstimatedAmount { get; set; }
    public string CurrencyCode { get; set; } = "SAR";
    public DateTime? TargetCloseDate { get; set; }

    public OpportunityStatus Status { get; set; } = OpportunityStatus.Open;
    public string? LossReasonCode { get; set; }
    public string? CompetitorName { get; set; }
    public string? CloseNotes { get; set; }
    public string? ApprovalEvidenceRef { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public Guid? ClosedByUserId { get; set; }

    public string? DirectCreateSource { get; set; }
    public string? DirectCreateRationale { get; set; }
    public string? ExitChecklistJson { get; set; }

    /// <summary>
    /// Concurrency token portable across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; set; } = Guid.NewGuid().ToByteArray();

    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();

    public bool IsClosed => Status is OpportunityStatus.Won or OpportunityStatus.Lost;

    public void MoveStage(Guid stageId, string stageKey, string labelEn, string? labelAr, int pipelineVersion)
    {
        if (IsClosed)
        {
            throw new InvalidOperationException("Cannot move stage on a closed opportunity.");
        }

        StageId = stageId;
        StageKey = stageKey;
        StageLabelEnSnapshot = labelEn;
        StageLabelArSnapshot = labelAr;
        PipelineVersionSnapshot = pipelineVersion;
        AdvanceRowVersion();
    }

    public void CloseWon(
        string closeNotes,
        DateTime closedAtUtc,
        Guid closedByUserId,
        DealKind dealKind,
        HqOutcomeKind? hqOutcomeKind = null,
        Guid? targetExistingTenantId = null,
        string? approvalEvidenceRef = null)
    {
        if (IsClosed)
        {
            throw new InvalidOperationException("Opportunity is already closed.");
        }

        LastActiveStageKey = StageKey;
        Status = OpportunityStatus.Won;
        CloseNotes = closeNotes;
        ClosedAtUtc = closedAtUtc;
        ClosedByUserId = closedByUserId;
        DealKind = dealKind;
        HqOutcomeKind = hqOutcomeKind;
        TargetExistingTenantId = targetExistingTenantId;
        ApprovalEvidenceRef = approvalEvidenceRef;
        AdvanceRowVersion();
    }

    public void CloseLost(
        string lossReasonCode,
        string? competitorName,
        DateTime closedAtUtc,
        Guid closedByUserId,
        string? closeNotes = null)
    {
        if (IsClosed)
        {
            throw new InvalidOperationException("Opportunity is already closed.");
        }

        LastActiveStageKey = StageKey;
        Status = OpportunityStatus.Lost;
        LossReasonCode = lossReasonCode;
        CompetitorName = competitorName;
        ClosedAtUtc = closedAtUtc;
        ClosedByUserId = closedByUserId;
        CloseNotes = closeNotes;
        AdvanceRowVersion();
    }

    public void Reopen(Guid stageId, string stageKey, string labelEn, string? labelAr, int pipelineVersion)
    {
        if (!IsClosed)
        {
            throw new InvalidOperationException("Cannot reopen an open opportunity.");
        }

        Status = OpportunityStatus.Open;
        StageId = stageId;
        StageKey = stageKey;
        StageLabelEnSnapshot = labelEn;
        StageLabelArSnapshot = labelAr;
        PipelineVersionSnapshot = pipelineVersion;
        ClosedAtUtc = null;
        ClosedByUserId = null;
        AdvanceRowVersion();
    }
}
