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

    /// <summary>
    /// Identifier of the active commercial sales pipeline.
    /// </summary>
    public Guid PipelineId { get; set; }

    /// <summary>
    /// Identifier of current active pipeline stage.
    /// </summary>
    public Guid StageId { get; set; }

    /// <summary>
    /// Canonical alphanumeric key of the current pipeline stage (e.g. "qualification", "proposal").
    /// </summary>
    public string StageKey { get; set; } = null!;

    /// <summary>
    /// English display label snapshot of current stage at time of stage entrance.
    /// </summary>
    public string StageLabelEnSnapshot { get; set; } = null!;

    /// <summary>
    /// Arabic display label snapshot of current stage at time of stage entrance.
    /// </summary>
    public string? StageLabelArSnapshot { get; set; }

    /// <summary>
    /// Snapshot of pipeline configuration version at time of stage entrance.
    /// </summary>
    public int PipelineVersionSnapshot { get; set; } = 1;

    /// <summary>
    /// Last active stage key prior to terminal closure (used for deterministic reopen per PD-3).
    /// </summary>
    public string? LastActiveStageKey { get; set; }

    /// <summary>
    /// Assigned sales representative user ID under D4/B row-level security.
    /// </summary>
    public Guid? OwnerUserId { get; set; }

    /// <summary>
    /// Assigned departmental team ID for shared visibility under D4/B.
    /// </summary>
    public Guid? OwnerTeamId { get; set; }

    /// <summary>
    /// Classification of commercial deal structure (NewBusiness, Expansion, Renewal).
    /// </summary>
    public DealKind DealKind { get; set; } = DealKind.NewBusiness;

    /// <summary>
    /// Strategic HQ outcome fulfillment mode (e.g. NewTenantProvisioning, ExistingTenantExpansion).
    /// </summary>
    public HqOutcomeKind? HqOutcomeKind { get; set; }

    /// <summary>
    /// Target tenant ID when outcome fulfills an expansion into an existing tenant.
    /// </summary>
    public Guid? TargetExistingTenantId { get; set; }

    /// <summary>
    /// Financial forecast deal amount (protected under Field-Level Security).
    /// </summary>
    public decimal EstimatedAmount { get; set; }

    /// <summary>
    /// ISO-4217 commercial currency code (e.g. "SAR", "AED", "USD").
    /// </summary>
    public string CurrencyCode { get; set; } = "SAR";

    /// <summary>
    /// Target close date for pipeline forecasting.
    /// </summary>
    public DateTime? TargetCloseDate { get; set; }

    /// <summary>
    /// High-level lifecycle state (Open, Won, Lost).
    /// </summary>
    public OpportunityStatus Status { get; set; } = OpportunityStatus.Open;

    /// <summary>
    /// Categorical loss reason code recorded upon deal closure.
    /// </summary>
    public string? LossReasonCode { get; set; }

    /// <summary>
    /// Optional competitor name if deal was lost to competition.
    /// </summary>
    public string? CompetitorName { get; set; }

    /// <summary>
    /// Executive win/loss rationale (protected under Field-Level Security).
    /// </summary>
    public string? CloseNotes { get; set; }

    /// <summary>
    /// External document or contract verification reference link.
    /// </summary>
    public string? ApprovalEvidenceRef { get; set; }

    /// <summary>
    /// UTC timestamp when deal was marked Won or Lost.
    /// </summary>
    public DateTime? ClosedAtUtc { get; set; }

    /// <summary>
    /// User ID of the sales manager who finalized deal closure.
    /// </summary>
    public Guid? ClosedByUserId { get; set; }

    /// <summary>
    /// Source provenance for directly created opportunities.
    /// </summary>
    public string? DirectCreateSource { get; set; }

    /// <summary>
    /// Justification text required for direct deal creation without prior lead.
    /// </summary>
    public string? DirectCreateRationale { get; set; }

    /// <summary>
    /// JSON payload storing completed exit checklist validation items.
    /// </summary>
    public string? ExitChecklistJson { get; set; }

    /// <summary>
    /// Stakeholder role of primary contact confirmed during stage progression (e.g. Decision Maker, Executive Sponsor).
    /// </summary>
    public string? PrimaryContactRole { get; set; }

    /// <summary>
    /// Indicates whether technical/commercial solution fit has been verified during stage progression.
    /// </summary>
    public bool SolutionFitConfirmed { get; set; }

    /// <summary>
    /// Concurrency token portable across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances concurrency token on every mutating state transition.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Indicates whether opportunity has reached terminal state (Won or Lost).
    /// </summary>
    public bool IsClosed => Status is OpportunityStatus.Won or OpportunityStatus.Lost;

    /// <summary>
    /// Transitions opportunity to a new active pipeline stage, snapshotting stage labels and advancing RowVersion.
    /// </summary>
    /// <param name="stageId">Target stage identifier.</param>
    /// <param name="stageKey">Target canonical stage key.</param>
    /// <param name="labelEn">English stage label snapshot.</param>
    /// <param name="labelAr">Optional Arabic stage label snapshot.</param>
    /// <param name="pipelineVersion">Pipeline configuration version snapshot.</param>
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

    /// <summary>
    /// Closes opportunity as Won, recording win rationale, timestamps, deal outcome kinds, and advancing RowVersion.
    /// </summary>
    /// <param name="closeNotes">Executive win justification notes.</param>
    /// <param name="closedAtUtc">UTC closure timestamp.</param>
    /// <param name="closedByUserId">User ID executing the closure.</param>
    /// <param name="dealKind">Commercial deal classification.</param>
    /// <param name="hqOutcomeKind">Optional strategic HQ fulfillment outcome.</param>
    /// <param name="targetExistingTenantId">Optional target tenant for account expansion.</param>
    /// <param name="approvalEvidenceRef">Optional signed contract/evidence reference.</param>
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

    /// <summary>
    /// Closes opportunity as Lost, recording loss reason code, competitor info, and advancing RowVersion.
    /// </summary>
    /// <param name="lossReasonCode">Categorical loss reason code.</param>
    /// <param name="competitorName">Optional name of competing solution chosen.</param>
    /// <param name="closedAtUtc">UTC closure timestamp.</param>
    /// <param name="closedByUserId">User ID executing the closure.</param>
    /// <param name="closeNotes">Optional post-mortem commentary.</param>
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

    /// <summary>
    /// Reopens a previously Won or Lost deal, restoring it into an active stage and clearing closure metadata.
    /// </summary>
    /// <param name="stageId">Active stage identifier to restore into.</param>
    /// <param name="stageKey">Active stage key.</param>
    /// <param name="labelEn">English stage label snapshot.</param>
    /// <param name="labelAr">Optional Arabic stage label snapshot.</param>
    /// <param name="pipelineVersion">Pipeline configuration version snapshot.</param>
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
