using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CRM.Domain.Enums;

namespace CRM.Domain.Entities;

/// <summary>
/// Server-authoritative commercial approval decision recorded for an opportunity workflow transition.
/// Replaces transient client flags with a persistent, auditable, payload-bound approval artifact.
/// </summary>
public class CrmApprovalDecision : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>
    /// Tenant identifier for multi-tenant isolation.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Target opportunity identifier.
    /// </summary>
    public Guid OpportunityId { get; set; }

    /// <summary>
    /// Target pipeline identifier (nullable for default legacy pipelines).
    /// </summary>
    public Guid? PipelineId { get; set; }

    /// <summary>
    /// Optional pipeline transition identifier that triggered this approval requirement.
    /// </summary>
    public Guid? TransitionId { get; set; }

    /// <summary>
    /// Stage key from which the opportunity is transitioning.
    /// </summary>
    public string FromStageKey { get; set; } = string.Empty;

    /// <summary>
    /// Stage key to which the opportunity is transitioning.
    /// </summary>
    public string ToStageKey { get; set; } = string.Empty;

    /// <summary>
    /// Scoped workflow approval role key (e.g. "pipe_role:finance_approver", "pipe_role:exec_approver").
    /// </summary>
    public string RoleKey { get; set; } = string.Empty;

    /// <summary>
    /// User identifier of the approver who recorded the decision.
    /// </summary>
    public Guid ApproverUserId { get; set; }

    /// <summary>
    /// Outcome status of the approval decision.
    /// </summary>
    public CrmApprovalDecisionStatus Status { get; set; } = CrmApprovalDecisionStatus.Approved;

    /// <summary>
    /// Snapshot of the opportunity's estimated commercial amount at the moment of approval.
    /// </summary>
    public decimal AmountSnapshot { get; set; }

    /// <summary>
    /// ISO 4217 currency code of the opportunity at approval time.
    /// </summary>
    public string CurrencyCode { get; set; } = "SAR";

    /// <summary>
    /// Optional executive or finance justification notes recorded with the decision.
    /// </summary>
    public string? DecisionNotes { get; set; }

    /// <summary>
    /// Deterministic SHA-256 hash of critical commercial terms (amount, currency, stages) for tamper detection.
    /// </summary>
    public string? PayloadHash { get; set; }

    /// <summary>
    /// UTC timestamp when the approval decision was recorded.
    /// </summary>
    public DateTime DecidedAtUtc { get; set; }
}
