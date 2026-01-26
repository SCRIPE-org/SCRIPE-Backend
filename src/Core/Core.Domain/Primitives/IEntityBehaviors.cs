namespace Core.Domain.Primitives;

/// <summary>
/// Interface for entities that support soft delete
/// </summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; }
    DateTime? DeletedAt { get; }
    Guid? DeletedBy { get; }

    void SoftDelete(Guid? deletedBy = null);
    void Restore();
}

/// <summary>
/// Interface for entities that can be activated/deactivated
/// </summary>
public interface IActivatable
{
    bool IsActive { get; }

    void Activate();
    void Deactivate();
}

/// <summary>
/// Interface for auditable entities with full tracking
/// </summary>
public interface IAuditable
{
    DateTime CreatedAt { get; }
    Guid? CreatedBy { get; }
    DateTime? ModifiedAt { get; }
    Guid? ModifiedBy { get; }

    void SetCreated(Guid? createdBy = null);
    void SetModified(Guid? modifiedBy = null);
}

/// <summary>
/// Interface for entities scoped to a specific site/tenant
/// </summary>
public interface ISiteScoped
{
    Guid SiteId { get; }
}
