using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Finance.Domain.Entities;

/// <summary>Individual allocation line on an operating expense across account and org dimensions.</summary>
public class ExpenseLine : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public long Version { get; set; } = 1;

    [Required]
    public Guid ExpenseId { get; set; }

    [Required]
    public Guid LegalEntityId { get; set; }

    [Required]
    public int LineNumber { get; set; }

    public Guid? CategoryId { get; set; }

    [Required]
    public Guid ExpenseAccountId { get; set; }

    public Guid? BranchId { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? Description { get; set; }

    [Required]
    public decimal Amount { get; set; }
}
