using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Contacts.Domain.Entities;

/// <summary>
/// ContactMergeCandidate entity
/// </summary>
public class ContactMergeCandidate : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid PrimaryContactId { get; set; }
    public virtual Contact PrimaryContactNavigation { get; set; } = null!;
    public Guid DuplicateContactId { get; set; }
    public virtual Contact DuplicateContactNavigation { get; set; } = null!;
    public MergeCandidateStatus Status { get; set; }
    public decimal MatchScore { get; set; }
    public string? Reason { get; set; }
}
