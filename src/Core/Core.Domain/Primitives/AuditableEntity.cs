namespace Core.Domain.Primitives;

/// <summary>
/// Auditable entity - Pure data class with audit fields.
/// Timestamps set by BaseDbContext.SaveChanges.
/// </summary>
public abstract class AuditableEntity<TId> : Entity<TId>, IAuditable
    where TId : struct
{
    public DateTime CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public Guid? ModifiedBy { get; set; }
}
