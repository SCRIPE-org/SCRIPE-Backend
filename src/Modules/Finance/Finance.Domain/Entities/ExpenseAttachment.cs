using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Finance.Domain.Entities;

/// <summary>Supporting receipt or invoice file attached to an operating expense.</summary>
public class ExpenseAttachment : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public long Version { get; set; } = 1;

    [Required]
    public Guid ExpenseId { get; set; }

    [Required]
    public Guid LegalEntityId { get; set; }

    [Required]
    public string Title { get; set; } = null!;

    [Required]
    public string FileName { get; set; } = null!;

    [Required]
    public string ContentType { get; set; } = null!;

    public long FileSize { get; set; }

    [Required]
    [AuditRedacted]
    public string DocumentMediaId { get; set; } = null!;
}
