using System.ComponentModel.DataAnnotations;

namespace Compliance.Domain.Entities;

/// <summary>
/// Tracks per-module execution status within a single DSR.
/// Enables partial completion — if one module fails, others can still complete.
/// The DsrExecutionJob retries failed modules on the next run.
/// </summary>
public class DsrModuleExecution : AuditableEntity<Guid>
{
    public Guid DataSubjectRequestId { get; set; }

    /// <summary>Denormalized tenant identifier (mirrors parent <see cref="DataSubjectRequest.TenantId"/>) for direct Row-Level Security enforcement.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Name of the module that executed (e.g., "Identity", "Entitlements").</summary>
    [Required, MaxLength(100)]
    public string ModuleName { get; set; } = null!;

    /// <summary>Whether this module's execution completed successfully.</summary>
    public bool IsCompleted { get; set; }

    /// <summary>Number of fields anonymized (for Erasure) or records exported (for Export).</summary>
    public int ProcessedCount { get; set; }

    /// <summary>Error message if the module execution failed.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(2000)]
    public string? ErrorMessage { get; set; }

    /// <summary>Number of retry attempts for this module.</summary>
    public int RetryCount { get; set; }

    public DateTime? CompletedAt { get; set; }

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public virtual DataSubjectRequest DataSubjectRequest { get; set; } = null!;
}
