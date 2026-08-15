using System.ComponentModel.DataAnnotations;
using Compliance.Domain.Enums;

namespace Compliance.Domain.Entities;

/// <summary>
/// Tenant-configurable retention policy rules.
/// Each rule defines how long a specific category of data is retained before anonymization.
/// Platform enforces guardrails: MinRetentionDays &lt;= ConfiguredDays &lt;= MaxRetentionDays.
/// </summary>
public class RetentionPolicy : AuditableEntity<Guid>
{
    /// <summary>Null means a global/system-level template, visible to every tenant via the tenant filter's null disjunct (see BaseDbContext.ApplyTenantFilters).</summary>
    public Guid? TenantId { get; set; }

    public Guid RegulationProfileId { get; set; }

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    public RetentionCategory Category { get; set; }

    /// <summary>
    /// Tenant-configured retention period in days.
    /// Must be within [MinRetentionDays, MaxRetentionDays].
    /// </summary>
    public int RetentionDays { get; set; }

    /// <summary>Platform minimum guardrail (cannot go below this). Default: 30 days.</summary>
    public int MinRetentionDays { get; set; } = 30;

    /// <summary>Platform maximum guardrail (cannot exceed this). Default: 2555 days (7 years).</summary>
    public int MaxRetentionDays { get; set; } = 2555;

    /// <summary>Action to take when data expires: Anonymize (default) or Delete.</summary>
    [MaxLength(20)]
    public string ExpiryAction { get; set; } = "Anonymize";

    /// <summary>
    /// When the RetentionEnforcementJob should next evaluate this policy.
    /// Updated after each evaluation. Enables tenant-level scheduling at massive scale.
    /// </summary>
    public DateTime NextEvaluationAt { get; set; } = DateTime.UtcNow.AddDays(1);

    public new bool IsActive { get; set; } = true;

    // Navigation
    public virtual RegulationProfile RegulationProfile { get; set; } = null!;
    public virtual ICollection<RetentionExecution> Executions { get; set; } = [];
}
