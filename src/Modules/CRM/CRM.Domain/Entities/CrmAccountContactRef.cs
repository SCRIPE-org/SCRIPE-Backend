using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Domain.Entities;

/// <summary>
/// Commercial account projection referencing a canonical Contacts Contact (D1=B).
/// Governed by D4/B row-level security.
/// </summary>
public class CrmAccountContactRef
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
    /// Canonical Contact ID in Contacts.
    /// </summary>
    public Guid CanonicalContactId { get; set; }

    /// <summary>
    /// Contact type snapshot (Organization=0, Person=1 per D1/B; no dummy companies).
    /// </summary>
    public ContactTypeSnapshot ContactTypeSnapshot { get; set; } = ContactTypeSnapshot.Organization;

    /// <summary>
    /// Commercial tier or account classification code (e.g. "Enterprise", "MidMarket").
    /// </summary>
    public string? CommercialTierCode { get; set; }

    /// <summary>
    /// Preferred billing currency for opportunities and quotes.
    /// </summary>
    public string? PreferredCurrencyCode { get; set; }

    /// <summary>
    /// Assigned account manager user ID under D4/B row-level security.
    /// </summary>
    public Guid? OwnerUserId { get; set; }

    /// <summary>
    /// Assigned sales team ID under D4/B.
    /// </summary>
    public Guid? OwnerTeamId { get; set; }

    /// <summary>
    /// General commercial account background and relationship notes.
    /// </summary>
    [AuditRedacted]
    public string? CommercialNotes { get; set; }

    /// <summary>
    /// Concurrency token portable across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances concurrency token on account updates.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
