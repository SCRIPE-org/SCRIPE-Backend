using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Finance.Domain.Entities;

/// <summary>Legal-entity scoped operating expense category mapped to a default Expense chart account.</summary>
public class ExpenseCategory : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public long Version { get; set; } = 1;

    [Required]
    public Guid LegalEntityId { get; set; }

    [Required]
    public string Code { get; set; } = null!;

    [Required]
    public string NameEn { get; set; } = null!;

    [Required]
    public string NameAr { get; set; } = null!;

    public string? Description { get; set; }
    public Guid? ParentCategoryId { get; set; }

    [Required]
    public Guid DefaultExpenseAccountId { get; set; }
}
