namespace Core.Domain.Primitives;

/// <summary>
/// Soft deletable interface
/// </summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; set; }
    DateTime? DeletedAt { get; set; }
    Guid? DeletedBy { get; set; }
}

/// <summary>
/// Extension methods for ISoftDeletable
/// </summary>
public static class SoftDeletableExtensions
{
    public static void SoftDelete(this ISoftDeletable entity, Guid? userId)
    {
        ArgumentNullException.ThrowIfNull(entity);
        entity.IsDeleted = true;
        entity.DeletedAt = DateTime.UtcNow;
        entity.DeletedBy = userId;
    }
}
