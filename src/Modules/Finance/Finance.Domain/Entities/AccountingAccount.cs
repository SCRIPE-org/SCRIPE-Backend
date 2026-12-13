using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Finance.Domain.Entities;

/// <summary>A tenant-owned account in a legal entity's chart of accounts.</summary>
public class AccountingAccount : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public long Version { get; set; } = 1;
        [Required]
    public string Code { get; set; } =
      null!;
        [Required]
    public string NameEn { get; set; } =
      null!;
        [Required]
    public string NameAr { get; set; } =
      null!;
        [Required]
    public Guid LegalEntityId { get; set; }
        public Guid? ParentAccountId { get; set; }
        [Required]
    public int AccountType { get; set; }
        [Required]
    public int NormalBalance { get; set; }
        public bool IsPostable { get; set; }
}
