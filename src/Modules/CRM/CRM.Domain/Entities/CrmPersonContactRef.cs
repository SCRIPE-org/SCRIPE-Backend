using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CRM.Domain.Interfaces;

namespace CRM.Domain.Entities;

/// <summary>
/// Commercial contact projection referencing a canonical Contacts Person contact (D1=B).
/// Governed by D4/B row-level security.
/// </summary>
public class CrmPersonContactRef
    : AuditableEntity<Guid>,
        ITenantAwareEntity,
        ICrmScopedRecord,
        IConcurrencyAwareEntity
{
    /// <summary>
    /// Tenant identifier for multi-tenant isolation.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Canonical Person Contact ID in Contacts.
    /// </summary>
    public Guid PersonContactId { get; set; }

    /// <summary>
    /// Optional primary account reference (CrmAccountContactRef).
    /// </summary>
    public Guid? PrimaryAccountId { get; set; }

    /// <summary>
    /// Professional job title or designation at the commercial organization.
    /// </summary>
    public string? JobTitleSnapshot { get; set; }

    /// <summary>
    /// Department name within the prospective organization.
    /// </summary>
    public string? DepartmentName { get; set; }

    /// <summary>
    /// Assigned contact relationship owner user ID under D4/B row-level security.
    /// </summary>
    public Guid? OwnerUserId { get; set; }

    /// <summary>
    /// Assigned sales team ID under D4/B.
    /// </summary>
    public Guid? OwnerTeamId { get; set; }

    /// <summary>
    /// Commercial relationship notes and context.
    /// </summary>
    [AuditRedacted]
    public string? CommercialNotes { get; set; }

    /// <summary>
    /// Concurrency token portable across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances concurrency token on contact updates.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
