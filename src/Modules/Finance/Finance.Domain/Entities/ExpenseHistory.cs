using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Finance.Domain.Expenses;

namespace Finance.Domain.Entities;

/// <summary>Immutable lifecycle and accounting audit entry for an operating expense.</summary>
public class ExpenseHistory : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public long Version { get; set; } = 1;

    [Required]
    public Guid ExpenseId { get; set; }

    [Required]
    public Guid LegalEntityId { get; set; }

    [Required]
    public string Action { get; set; } = null!;

    public ExpenseStatus? FromStatus { get; set; }
    public ExpenseStatus? ToStatus { get; set; }
    public Guid? ActorUserId { get; set; }
    public string? ActorDisplayName { get; set; }
    public string? MetadataJson { get; set; }

    [Required]
    public DateTime OccurredAtUtc { get; set; }
}
