using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CRM.Domain.Common;

namespace CRM.Domain.Entities;

/// <summary>
/// Commercial contact projection referencing a canonical PartyKernel Person party (D1=B).
/// Governed by D4/B row-level security.
/// </summary>
public class CrmContactPartyRef : AuditableEntity<Guid>, ITenantAwareEntity, ICrmScopedRecord, IConcurrencyAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Canonical Person Party ID in PartyKernel.
    /// </summary>
    public Guid PersonPartyId { get; set; }

    /// <summary>
    /// Optional primary account reference (CrmAccountPartyRef).
    /// </summary>
    public Guid? PrimaryAccountId { get; set; }

    public string? JobTitleSnapshot { get; set; }
    public string? DepartmentName { get; set; }

    public Guid? OwnerUserId { get; set; }
    public Guid? OwnerTeamId { get; set; }

    public string? CommercialNotes { get; set; }

    /// <summary>
    /// Concurrency token portable across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; set; } = Guid.NewGuid().ToByteArray();

    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
