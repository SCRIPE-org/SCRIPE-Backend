using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CRM.Domain.Common;
using CRM.Domain.Enums;

namespace CRM.Domain.Entities;

/// <summary>
/// Commercial account projection referencing a canonical PartyKernel Party (D1=B).
/// Governed by D4/B row-level security.
/// </summary>
public class CrmAccountPartyRef : AuditableEntity<Guid>, ITenantAwareEntity, ICrmScopedRecord, IConcurrencyAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Canonical Party ID in PartyKernel.
    /// </summary>
    public Guid PartyId { get; set; }

    /// <summary>
    /// Party type snapshot (Organization=0, Person=1 per D1/B; no dummy companies).
    /// </summary>
    public PartyTypeSnapshot PartyTypeSnapshot { get; set; } = PartyTypeSnapshot.Organization;

    public string? CommercialTierCode { get; set; }
    public string? PreferredCurrencyCode { get; set; }

    public Guid? OwnerUserId { get; set; }
    public Guid? OwnerTeamId { get; set; }

    public string? CommercialNotes { get; set; }

    /// <summary>
    /// Concurrency token portable across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; set; } = Guid.NewGuid().ToByteArray();

    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
