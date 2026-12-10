using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CRM.Domain.Enums;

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
    /// Target entity type governed by this pipeline ("deal" | "lead").
    /// </summary>
    public string EntityType { get; set; } = "deal";

    /// <summary>
    /// Indicates whether this pipeline is the active default for its entity type.
    /// </summary>
    public bool IsDefault { get; set; } = true;

    /// <summary>
    /// Access boundary mode (<see cref="CrmPipelineAccessMode.Standard"/> or <see cref="CrmPipelineAccessMode.Restricted"/>).
    /// Restricted pipelines enforce an independent mandatory ACL gate even for tenant-wide readers (Option D Section 2B).
    /// </summary>
    public CrmPipelineAccessMode AccessMode { get; set; } = CrmPipelineAccessMode.Standard;

    /// <summary>
    /// Optional JSON dictionary of pipeline-level metadata properties.
    /// </summary>
    public string? PropertiesJson { get; set; }

    /// <summary>
    /// Optional JSON definition of explicit forward, backward, and any-to-any workflow transitions and port metadata.
    /// </summary>
    public string? TransitionsJson { get; set; }

    /// <summary>
    /// Child collection of contiguous stages ordered 1..N (minimum 2 stages).
    /// </summary>
    public virtual ICollection<CrmPipelineStage> Stages { get; set; } =
        new List<CrmPipelineStage>();

    /// <summary>
    /// Child collection of structured workflow transitions and 4-category rules.
    /// </summary>
    public virtual ICollection<CrmPipelineTransition> Transitions { get; set; } =
        new List<CrmPipelineTransition>();
}
