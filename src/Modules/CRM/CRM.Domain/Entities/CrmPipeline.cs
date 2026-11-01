using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CRM.Domain.Entities;

/// <summary>
/// CRM Pipeline configuration aggregate.
/// </summary>
public class CrmPipeline : AuditableEntity<Guid>, ITenantAwareEntity, IConcurrencyAwareEntity
{
    public Guid? TenantId { get; set; }

    public string Key { get; set; } = null!;
    public string NameEn { get; set; } = null!;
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

    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();

    public virtual ICollection<CrmPipelineStage> Stages { get; set; } = new List<CrmPipelineStage>();
}
