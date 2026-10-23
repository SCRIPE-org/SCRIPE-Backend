using System.ComponentModel.DataAnnotations;

namespace Compliance.Domain.Entities;

/// <summary>
/// Log of each retention enforcement job execution for a specific policy.
/// Provides an audit trail of what data was anonymized/deleted and when.
/// </summary>
public class RetentionExecution : AuditableEntity<Guid>
{
    public Guid RetentionPolicyId { get; set; }

    /// <summary>Number of records processed in this execution.</summary>
    public int RecordsProcessed { get; set; }

    /// <summary>Number of records anonymized.</summary>
    public int RecordsAnonymized { get; set; }

    /// <summary>Number of records deleted (when ExpiryAction = "Delete").</summary>
    public int RecordsDeleted { get; set; }

    public bool IsSuccessful { get; set; }

    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(2000)]
    public string? ErrorMessage { get; set; }

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;

    public DateTime? CompletedAt { get; set; }

    public TimeSpan? Duration => CompletedAt.HasValue ? CompletedAt.Value - StartedAt : null;

    // Navigation
    public virtual RetentionPolicy RetentionPolicy { get; set; } = null!;
}
