namespace Core.Domain.Primitives;

/// <summary>
/// Auditable entity with full change tracking.
/// Use for entities where you need to know who/when created/modified.
/// </summary>
/// <typeparam name="TId">The type of the entity identifier</typeparam>
public abstract class AuditableEntity<TId> : Entity<TId>, IAuditable
    where TId : struct
{
    /// <summary>
    /// When the entity was created (UTC)
    /// </summary>
    public DateTime CreatedAt { get; protected set; }

    /// <summary>
    /// Who created the entity
    /// </summary>
    public Guid? CreatedBy { get; protected set; }

    /// <summary>
    /// When the entity was last modified (UTC)
    /// </summary>
    public DateTime? ModifiedAt { get; protected set; }

    /// <summary>
    /// Who last modified the entity
    /// </summary>
    public Guid? ModifiedBy { get; protected set; }

    /// <summary>
    /// Set creation audit fields. Called by SaveChanges interceptor.
    /// </summary>
    public virtual void SetCreated(Guid? createdBy = null)
    {
        CreatedAt = DateTime.UtcNow;
        CreatedBy = createdBy;
    }

    /// <summary>
    /// Set modification audit fields. Called by SaveChanges interceptor.
    /// </summary>
    public virtual void SetModified(Guid? modifiedBy = null)
    {
        ModifiedAt = DateTime.UtcNow;
        ModifiedBy = modifiedBy;
    }

    /// <summary>
    /// Override soft delete to also set modified audit
    /// </summary>
    public override void SoftDelete(Guid? deletedBy = null)
    {
        base.SoftDelete(deletedBy);
        SetModified(deletedBy);
    }
}
