using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CRM.Domain.Entities;

/// <summary>
/// CRM Pipeline configuration aggregate.
/// </summary>
public class CrmPipeline : AuditableEntity<Guid>, ITenantAwareEntity, IConcurrencyAwareEntity
{
    /// <summary>
    /// Tenant identifier for multi-tenant isolation.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Unique pipeline identifier key (e.g. "default").
    /// </summary>
    public string Key { get; set; } = null!;

    /// <summary>
    /// English display name of pipeline.
    /// </summary>
    public string NameEn { get; set; } = null!;

    /// <summary>
    /// Optional Arabic display name of pipeline.
    /// </summary>
    public string? NameAr { get; set; }

    /// <summary>
    /// Configuration version incremented monotonically on every stage/order mutation.
    /// </summary>
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public int Version { get; set; } = 1;

    /// <summary>
    /// Concurrency token portable across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the concurrency token when stages or ordering are modified.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Optional JSON definition of explicit forward, backward, and any-to-any workflow transitions and port metadata.
    /// </summary>
    public string? TransitionsJson { get; set; }

    /// <summary>
    /// Child collection of contiguous stages ordered 1..N (minimum 2 stages).
    /// </summary>
    public virtual ICollection<CrmPipelineStage> Stages { get; set; } = new List<CrmPipelineStage>();
}
