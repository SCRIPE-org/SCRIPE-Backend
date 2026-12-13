using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Finance.Domain.Accounting;

namespace Finance.Domain.Entities;

/// <summary>Double-entry accounting journal header scoped to a tenant, legal entity, and period.</summary>
public class JournalEntry : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public long Version { get; set; } = 1;

    [Required]
    public Guid LegalEntityId { get; set; }

    [Required]
    public Guid AccountingPeriodId { get; set; }

    [Required]
    public string EntryNumber { get; set; } = null!;

    [Required]
    public DateOnly EntryDate { get; set; }

    [Required]
    public string Description { get; set; } = null!;

    [Required]
    public string CurrencyCode { get; set; } = "EGP";

    public string? Reference { get; set; }

    [Required]
    public JournalEntryStatus Status { get; set; } = JournalEntryStatus.Draft;

    public decimal TotalDebit { get; set; }
    public decimal TotalCredit { get; set; }

    public DateTime? PostedAt { get; set; }
    public Guid? PostedBy { get; set; }

    public Guid? ReversalOfEntryId { get; set; }
    public Guid? ReversedByEntryId { get; set; }

    /// <summary>True only when the entry is an unposted, non-deleted draft.</summary>
    public bool CanEdit => Status == JournalEntryStatus.Draft && !IsDeleted;
}
