using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CRM.Domain.Entities;

/// <summary>
/// Individual rule entry attached to a <see cref="CrmPipelineTransition"/> (`SCRIPE-751` / `SCRIPE-767`).
/// Categorized into `Restrict`, `RequestInput`, `ValidateDetails`, or `PerformAction`.
/// </summary>
public class CrmPipelineRule : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>
    /// Tenant identifier for multi-tenant isolation.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Parent workflow transition identifier.
    /// </summary>
    public Guid TransitionId { get; set; }

    /// <summary>
    /// EF Core navigation reference to parent transition.
    /// </summary>
    public virtual CrmPipelineTransition Transition { get; set; } = null!;

    /// <summary>
    /// Rule category (`Restrict` | `RequestInput` | `ValidateDetails` | `PerformAction`).
    /// </summary>
    public string Category { get; set; } = "ValidateDetails";

    /// <summary>
    /// Canonical rule catalog key (e.g. `restrict.approval_required`, `validate.buying_committee_role`, `action.convert_lead_to_deal`).
    /// </summary>
    public string RuleTypeKey { get; set; } = null!;

    /// <summary>
    /// English display title of the rule.
    /// </summary>
    public string TitleEn { get; set; } = string.Empty;

    /// <summary>
    /// Arabic display title of the rule.
    /// </summary>
    public string? TitleAr { get; set; }

    /// <summary>
    /// JSON configuration parameters for the rule evaluator.
    /// </summary>
    public string? ConfigurationJson { get; set; }

    /// <summary>
    /// Deterministic evaluation order within the category.
    /// </summary>
    public int SortOrder { get; set; } = 1;
}
