namespace Core.Domain.Primitives;

/// <summary>
/// Auditable interface - tracks creation and modification
/// </summary>
public interface IAuditable
{
    DateTime CreatedAt { get; set; }
    Guid? CreatedBy { get; set; }
    DateTime? ModifiedAt { get; set; }
    Guid? ModifiedBy { get; set; }
}

/// <summary>
/// Extension methods for IAuditable
/// </summary>
public static class AuditableExtensions
{
    public static void SetCreated(this IAuditable entity, Guid? userId)
    {
        ArgumentNullException.ThrowIfNull(entity);
        entity.CreatedAt = DateTime.UtcNow;
        entity.CreatedBy = userId;
    }

    public static void SetModified(this IAuditable entity, Guid? userId)
    {
        ArgumentNullException.ThrowIfNull(entity);
        entity.ModifiedAt = DateTime.UtcNow;
        entity.ModifiedBy = userId;
    }
}
