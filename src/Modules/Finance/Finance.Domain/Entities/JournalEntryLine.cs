using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Finance.Domain.Entities;

/// <summary>Debit or credit line belonging to a <see cref="JournalEntry"/>.</summary>
public class JournalEntryLine : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public long Version { get; set; } = 1;

    [Required]
    public Guid JournalEntryId { get; set; }

    [Required]
    public Guid LegalEntityId { get; set; }

    [Required]
    public Guid AccountingAccountId { get; set; }

    public Guid? BranchId { get; set; }
    public Guid? DepartmentId { get; set; }

    [Required]
    public int LineNumber { get; set; }

    public string? Description { get; set; }
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
}
